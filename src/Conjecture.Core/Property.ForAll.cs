// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

using Conjecture.Internal;

namespace Conjecture;

public static partial class Property
{
    // An async lambda fits both Task and ValueTask, and C# asks which one is meant. A lambda that calls a method that returns a
    // ValueTask also fits Action, which would lose its failure. So Task comes first, then ValueTask, then the ones that don't wait.
    private const int TaskPriority = 2;
    private const int ValueTaskPriority = 1;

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
        }, SettingsFor(assertion, settings), cancellationToken);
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
        }, SettingsFor(assertion, settings), cancellationToken);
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
    [OverloadResolutionPriority(TaskPriority)]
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
        }, SettingsFor(assertion, settings), cancellationToken);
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
    [OverloadResolutionPriority(TaskPriority)]
    public static Task ForAll<T>(
        Strategy<T> strategy,
        Func<T, Task<bool>> assertion,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assertion);
        return Run(strategy, async value => TestCaseHelper.ThrowIfFalse(await assertion(value)), SettingsFor(assertion, settings), cancellationToken);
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
    [OverloadResolutionPriority(ValueTaskPriority)]
    public static Task ForAll<T>(
        Strategy<T> strategy,
        Func<T, ValueTask> assertion,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assertion);
        return Run(strategy, value => assertion(value).AsTask(), SettingsFor(assertion, settings), cancellationToken);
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
    [OverloadResolutionPriority(ValueTaskPriority)]
    public static Task ForAll<T>(
        Strategy<T> strategy,
        Func<T, ValueTask<bool>> assertion,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assertion);
        return Run(strategy, async value => TestCaseHelper.ThrowIfFalse(await assertion(value)), SettingsFor(assertion, settings), cancellationToken);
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
        var result = await RunExamples(
            runner.Run,
            SettingsResolver.Resolve(settings, machine.GetType().Assembly) with { Test = machine.GetType() },
            (_, seed) => runner.DescribeLastExample(seed),
            cancellationToken);
        if (!result.Passed)
        {
            throw new PropertyFailedException(CounterexampleFormatter.FormatAll(result, runner.FormatFailure), result.Failure);
        }
    }

    private static ConjectureSettings SettingsFor(Delegate assertion, ConjectureSettings? settings)
    {
        return SettingsResolver.Resolve(settings, assertion.Method.Module.Assembly) with { Test = assertion.Method };
    }

    private static async Task Run<T>(
        Strategy<T> strategy,
        Func<T, Task> assertion,
        ConjectureSettings settings,
        CancellationToken cancellationToken)
    {
        var result = await RunValues(strategy, (_, value) => assertion(value), settings, cancellationToken);
        if (!result.Passed)
        {
            throw new PropertyFailedException(
                CounterexampleFormatter.FormatAll(result, failure => FormatFailure(failure, strategy)), result.Failure);
        }
    }

    private static async Task<TestRunResult> RunValues<T>(
        Strategy<T> strategy,
        Func<ConjectureData, T, Task> assertion,
        ConjectureSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(strategy);

        var names = (settings.Test as MethodInfo)?.GetParameters() is [.., var parameter] && parameter.ParameterType == typeof(T) ? TupleNames.Of(parameter, typeof(T)) : null;
        return await RunExamples(
            data =>
            {
                data.StartArgument();
                var value = strategy.Generate(data);
                data.EndArgument(strategy.Label ?? "value", value, names);
                data.NoteInput();
                return assertion(data, value);
            },
            settings,
            (nodes, seed) => CounterexampleFormatter.FormatExample(Replay(nodes, strategy), seed, hasAttribute: false),
            cancellationToken);
    }

    private static async Task<TestRunResult> RunExamples(
        Func<ConjectureData, Task> example,
        ConjectureSettings settings,
        Func<IReadOnlyList<IRNode>, ulong?, string>? describe,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var assertions = NUnitAssertions.Failed;
            var assertionCount = assertions?.Count ?? 0;
            try
            {
                await example(data);
            }
            catch
            {
                NUnitAssertions.TakeBack(assertions, assertionCount);
                throw;
            }
        }, describe);

        // The runner counts a cancelled example as a failed one.
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    private static List<(string Name, object Value)> Replay<T>(IReadOnlyList<IRNode> nodes, Strategy<T> strategy)
    {
        return FailedValue.Replay(nodes, [(strategy.Label ?? "value", data => strategy.Generate(data))]);
    }

    private static string FormatFailure<T>(TestRunResult result, Strategy<T> strategy)
    {
        StringBuilder message = new(CounterexampleFormatter.Format(
            Replay(result.Counterexample!, strategy),
            result.Seed,
            result.ExampleCount,
            result.ShrinkCount,
            result.TargetingScores,
            hasAttribute: false,
            result.Explanation));
        CounterexampleFormatter.AppendShrinkingStopped(message, result);
        return message.ToString();
    }
}