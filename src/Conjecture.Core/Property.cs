// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Text;

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Runs properties without a test attribute, for example in a script or inside another test.</summary>
[SuppressMessage("ApiDesign", "RS0026", Justification = "The overloads differ in the type of the second argument.")]
public static class Property
{
    /// <summary>Rejects the current example if <paramref name="condition"/> is <see langword="false"/>. Another example is tried instead.</summary>
    /// <param name="condition">What must be true for the example to make sense.</param>
    public static void Assume(bool condition)
    {
        if (!condition)
        {
            throw new UnsatisfiedAssumptionException();
        }
    }

    /// <summary>Records a number that later examples try to make larger. Only works inside a property test.</summary>
    /// <param name="observation">The value to maximize. Must be finite (not NaN or Infinity).</param>
    /// <param name="label">Tells several observations in one test apart. Each label is maximized on its own.</param>
    public static void Maximize(double observation, string label = "default")
    {
        var data = CurrentExample.Data.Value
            ?? throw new InvalidOperationException("Property.Maximize and Property.Minimize only work inside a property test.");
        data.RecordObservation(label, observation);
    }

    /// <summary>Records a number that later examples try to make smaller. Only works inside a property test.</summary>
    /// <param name="observation">The value to minimize. Must be finite (not NaN or Infinity).</param>
    /// <param name="label">Tells several observations in one test apart. Each label is minimized on its own.</param>
    public static void Minimize(double observation, string label = "default")
    {
        Maximize(-observation, label);
    }

    /// <summary>Prototype: counts how many examples <paramref name="condition"/> is true for, and fails the test if there are too few.</summary>
    internal static void Label(string label, bool condition, double atLeast = 0)
    {
        var data = CurrentExample.Data.Value
            ?? throw new InvalidOperationException("Property.Label only works inside a property test.");
        data.AddLabel(label, condition, atLeast);
    }

    /// <summary>Checks that <paramref name="assertion"/> doesn't throw for generated values.</summary>
    /// <typeparam name="T">The type of value under test.</typeparam>
    /// <param name="strategy">Strategy used to generate test inputs.</param>
    /// <param name="assertion">The property body. Throws to fail.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="assertion"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when a falsifying example is found.</exception>
    public static Task ForAll<T>(
        Strategy<T> strategy,
        Action<T> assertion,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assertion);
        return Run(strategy, value =>
        {
            assertion(value);
            return Task.CompletedTask;
        }, settings ?? DefaultsFor(assertion), cancellationToken);
    }

    /// <summary>Checks that <paramref name="assertion"/> returns <see langword="true"/> for generated values.</summary>
    /// <typeparam name="T">The type of value under test.</typeparam>
    /// <param name="strategy">Strategy used to generate test inputs.</param>
    /// <param name="assertion">The property body. Returns <see langword="false"/> or throws to fail.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="assertion"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when a falsifying example is found.</exception>
    public static Task ForAll<T>(
        Strategy<T> strategy,
        Func<T, bool> assertion,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assertion);
        return Run(strategy, value =>
        {
            TestCaseHelper.ThrowIfFalse(assertion(value));
            return Task.CompletedTask;
        }, settings ?? DefaultsFor(assertion), cancellationToken);
    }

    /// <summary>Checks that <paramref name="assertion"/> completes for generated values.</summary>
    /// <typeparam name="T">The type of value under test.</typeparam>
    /// <param name="strategy">Strategy used to generate test inputs.</param>
    /// <param name="assertion">The property body. Throws to fail.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="assertion"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when a falsifying example is found.</exception>
    public static Task ForAll<T>(
        Strategy<T> strategy,
        Func<T, Task> assertion,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assertion);
        return Run(strategy, async value =>
        {
            var task = assertion(value);
            await task;
            if (task is Task<bool> result)
            {
                TestCaseHelper.ThrowIfFalse(await result);
            }
        }, settings ?? DefaultsFor(assertion), cancellationToken);
    }

    /// <summary>Checks that <paramref name="assertion"/> returns <see langword="true"/> for generated values.</summary>
    /// <typeparam name="T">The type of value under test.</typeparam>
    /// <param name="strategy">Strategy used to generate test inputs.</param>
    /// <param name="assertion">The property body. Returns <see langword="false"/> or throws to fail.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="assertion"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when a falsifying example is found.</exception>
    public static Task ForAll<T>(
        Strategy<T> strategy,
        Func<T, Task<bool>> assertion,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assertion);
        return Run(strategy, async value => TestCaseHelper.ThrowIfFalse(await assertion(value)), settings ?? DefaultsFor(assertion), cancellationToken);
    }

    /// <summary>
    /// Runs random command sequences against <paramref name="machine"/> and checks its invariant after each command.
    /// </summary>
    /// <typeparam name="TState">The type representing the system's state.</typeparam>
    /// <typeparam name="TCommand">The type representing a command that can be applied to the state.</typeparam>
    /// <param name="machine">The state machine that models the expected behavior.</param>
    /// <param name="maxSteps">The most commands to run in one example.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="machine"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled. Also passed to the machine.</param>
    /// <exception cref="PropertyFailedException">Thrown when a command or the invariant fails.</exception>
    public static async Task ForAll<TState, TCommand>(
        IStateMachineAsync<TState, TCommand> machine,
        int maxSteps = 50,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentOutOfRangeException.ThrowIfNegative(maxSteps);

        AsyncStateMachineRunner<TState, TCommand> runner = new(machine, maxSteps, cancellationToken);
        var result = await RunExamples(runner.Run, settings ?? SettingsResolver.Resolve(machine.GetType().Assembly), cancellationToken);
        if (!result.Passed)
        {
            throw new PropertyFailedException(runner.FormatFailure(result), result.Failure);
        }
    }

    private static ConjectureSettings DefaultsFor(Delegate assertion)
    {
        return SettingsResolver.Resolve(assertion.Method.Module.Assembly);
    }

    private static async Task Run<T>(
        Strategy<T> strategy,
        Func<T, Task> assertion,
        ConjectureSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(strategy);

        var result = await RunExamples(
            data =>
            {
                data.UseConstantsOf(assertion.Method);
                data.StartArgument();
                var value = strategy.Generate(data);
                data.EndArgument(value);
                return assertion(value);
            },
            settings,
            cancellationToken);

        if (!result.Passed)
        {
            throw new PropertyFailedException(FormatFailure(result, strategy), result.Failure);
        }
    }

    private static async Task<TestRunResult> RunExamples(
        Func<ConjectureData, Task> example,
        ConjectureSettings settings,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            await example(data);
        });

        // The runner counts a cancelled example as a failed one.
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    private static string FormatFailure<T>(TestRunResult result, Strategy<T> strategy)
    {
        var value = strategy.Generate(ConjectureData.ForRecord(result.Counterexample!));
        StringBuilder message = new(CounterexampleFormatter.Format(
            [(strategy.Label ?? "value", (object)value!)],
            result.Seed,
            result.ExampleCount,
            result.ShrinkCount,
            result.TargetingScores,
            hasAttribute: false,
            result.Explanation));
        CounterexampleFormatter.AppendFailure(message, result);
        return message.ToString();
    }
}