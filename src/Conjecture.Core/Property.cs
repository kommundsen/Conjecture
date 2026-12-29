// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

using Conjecture.Internal;

using Microsoft.Extensions.Logging;

namespace Conjecture;

/// <summary>Runs properties without a test attribute, for example in a script or inside another test.</summary>
[SuppressMessage("ApiDesign", "RS0026", Justification = "The overloads differ in the type of the second argument.")]
public static class Property
{
    // An async lambda fits both Task and ValueTask, and C# asks which one is meant. A lambda that calls a method that returns a
    // ValueTask also fits Action, which would lose its failure. So Task comes first, then ValueTask, then the ones that don't wait.
    private const int TaskPriority = 2;
    private const int ValueTaskPriority = 1;

    /// <summary>Rejects the current example if <paramref name="condition"/> is <see langword="false"/>. Another example is tried instead.</summary>
    /// <param name="condition">What must be true for the example to make sense.</param>
    public static void Assume(bool condition)
    {
        if (!condition)
        {
            throw new UnsatisfiedAssumptionException();
        }
    }

    /// <summary>
    /// Records a number that later examples try to make larger. Only works inside a property test. For an <c>[Example]</c>, it does nothing.
    /// </summary>
    /// <param name="observation">The value to maximize. Must be finite (not NaN or Infinity).</param>
    /// <param name="label">Tells several observations in one test apart. Each label is maximized on its own.</param>
    public static void Maximize(double observation, string label = "default")
    {
        var data = CurrentExample.Data.Value
            ?? throw new InvalidOperationException("Property.Maximize and Property.Minimize only work inside a property test.");
        data.RecordObservation(label, observation);
    }

    /// <summary>
    /// Records a number that later examples try to make smaller. Only works inside a property test. For an <c>[Example]</c>, it does nothing.
    /// </summary>
    /// <param name="observation">The value to minimize. Must be finite (not NaN or Infinity).</param>
    /// <param name="label">Tells several observations in one test apart. Each label is minimized on its own.</param>
    public static void Minimize(double observation, string label = "default")
    {
        Maximize(-observation, label);
    }

    /// <summary>
    /// Counts the examples that <paramref name="condition"/> is <see langword="true"/> for. The test output shows their share,
    /// and <paramref name="atLeast"/> makes the test fail when they are too rare.
    /// </summary>
    /// <remarks>
    /// Call it in every example, before anything that returns early. An example that doesn't get here counts as one without the
    /// label. Outside of a property test, and for an <c>[Example]</c>, it does nothing.
    /// </remarks>
    /// <param name="label">What to call these examples.</param>
    /// <param name="condition">Whether the current example is one of them.</param>
    /// <param name="atLeast">
    /// The lowest share that is enough, such as 0.1 for 10%. When the share is lower, more examples run until it is clear that
    /// this isn't chance.
    /// </param>
    /// <example>
    /// <code>
    /// [PropertyTest]
    /// public void Search_finds_every_item(List&lt;int&gt; items, int x)
    /// {
    ///     Property.Label("x is in the list", items.Contains(x), atLeast: 0.1);
    ///     Assert.Equal(items.Contains(x), Search(items, x));
    /// }
    /// </code>
    /// </example>
    public static void Label(string label, bool condition, double atLeast = 0)
    {
        ArgumentException.ThrowIfNullOrEmpty(label);
        if (double.IsNaN(atLeast) || atLeast < 0 || atLeast > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(atLeast), atLeast, "Must be from 0 to 1, such as 0.1 for 10%.");
        }

        CurrentExample.Data.Value?.AddLabel(label, condition, atLeast);
    }

    /// <summary>Counts the examples that get here, or those with the same text. The test output shows their share.</summary>
    /// <remarks>
    /// The text can depend on the input. The output shows a limited number of texts, so use one for each kind of input and not for
    /// each value. Outside of a property test, and for an <c>[Example]</c>, it does nothing.
    /// </remarks>
    /// <param name="label">What to call these examples.</param>
    /// <example>
    /// <code>
    /// [PropertyTest]
    /// public void Total_is_never_negative(Order order)
    /// {
    ///     Property.Label($"paid by {order.Payment}");
    ///     Assert.True(order.Total >= 0);
    /// }
    /// </code>
    /// </example>
    public static void Label(string label)
    {
        Label(label, condition: true);
    }

    /// <summary>
    /// Skips a bug that you know about, so that the test can find the next one. When <paramref name="condition"/> is
    /// <see langword="true"/> and the current example fails, another example is tried instead.
    /// </summary>
    /// <remarks>
    /// Call it before the code that fails. The example still runs, and the test output says how many examples failed with the bug, or
    /// that it may be fixed. Outside of a property test, and for an <c>[Example]</c>, it does nothing.
    /// </remarks>
    /// <param name="description">What to call the bug, such as the number of its issue.</param>
    /// <param name="condition">Whether the current input has the bug. Each failure of this example then counts as the bug.</param>
    /// <example>
    /// <code>
    /// [PropertyTest]
    /// public void Text_survives_a_round_trip(string text)
    /// {
    ///     Property.KnownBug("#123: loses a carriage return", text.Contains('\r'));
    ///     Assert.Equal(text, Parse(Format(text)));
    /// }
    /// </code>
    /// </example>
    public static void KnownBug(string description, bool condition)
    {
        ArgumentException.ThrowIfNullOrEmpty(description);
        CurrentExample.Data.Value?.AddKnownBug(description, condition);
    }

    /// <summary>
    /// Skips a bug that you know by its exception, so that the test can find the next one. When the current example fails and
    /// <paramref name="isBug"/> returns <see langword="true"/>, another example is tried instead.
    /// </summary>
    /// <remarks>
    /// Call it before the code that fails. The test output says how many examples failed with the bug, or that it may be fixed.
    /// Outside of a property test, and for an <c>[Example]</c>, it does nothing.
    /// </remarks>
    /// <param name="description">What to call the bug, such as the number of its issue.</param>
    /// <param name="isBug">Gets what the example threw, and says whether that is the bug. It can look at the input too. For a failure of another method of <see cref="Property"/> in the test, it gets the <see cref="PropertyFailedException"/> and then the exception inside it.</param>
    /// <example>
    /// <code>
    /// Property.KnownBug("#124", exception => exception is IndexOutOfRangeException);
    /// </code>
    /// </example>
    public static void KnownBug(string description, Func<Exception, bool> isBug)
    {
        ArgumentException.ThrowIfNullOrEmpty(description);
        ArgumentNullException.ThrowIfNull(isBug);
        CurrentExample.Data.Value?.AddKnownBug(description, isBug);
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
    /// Checks that two implementations give the same answers, such as old and new code after refactoring, or a fast method and a
    /// simple one. An exception is an answer too, and only its type counts.
    /// </summary>
    /// <remarks>
    /// Without a <paramref name="comparer"/>, collections are equal when their elements are. An <c>Equals</c> that someone wrote decides
    /// for its type. Other records and structs compare their fields, and other classes their public properties and fields.
    /// </remarks>
    /// <typeparam name="T">The type of the input.</typeparam>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="strategy">Strategy for the input. Both implementations get an equal input of their own, so they may change it.</param>
    /// <param name="expected">The implementation that is right, such as the old code.</param>
    /// <param name="actual">The implementation to check, such as the new code.</param>
    /// <param name="comparer">Decides whether two results are equal, for example when small differences don't matter.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="actual"/> or <paramref name="expected"/> applies, or else the defaults. A lambda is in the assembly of the test,
    /// and a method that is passed by its name is where it was written.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when the answers differ.</exception>
    /// <exception cref="ConjectureException">Thrown when both implementations throw for every input, so no result was compared.</exception>
    /// <example>
    /// <code>
    /// await Property.ForAllEqual(Strategy.Strings(), title => OldSlug.From(title), title => NewSlug.From(title));
    /// </code>
    /// </example>
    public static Task ForAllEqual<T, TResult>(
        Strategy<T> strategy,
        Func<T, TResult> expected,
        Func<T, TResult> actual,
        IEqualityComparer<TResult>? comparer = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        return RunEqual(
            strategy, input => expected(input), input => actual(input), comparer, SettingsFor(expected, actual, settings), cancellationToken);
    }

    /// <summary>
    /// Checks that two asynchronous implementations give the same answers, such as old and new code after refactoring. Works like
    /// the overload without tasks.
    /// </summary>
    /// <remarks>
    /// Without a <paramref name="comparer"/>, collections are equal when their elements are. An <c>Equals</c> that someone wrote decides
    /// for its type. Other records and structs compare their fields, and other classes their public properties and fields.
    /// </remarks>
    /// <typeparam name="T">The type of the input.</typeparam>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="strategy">Strategy for the input. Both implementations get an equal input of their own, so they may change it.</param>
    /// <param name="expected">The implementation that is right, such as the old code.</param>
    /// <param name="actual">The implementation to check, such as the new code.</param>
    /// <param name="comparer">Decides whether two results are equal, for example when small differences don't matter.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="actual"/> or <paramref name="expected"/> applies, or else the defaults. A lambda is in the assembly of the test,
    /// and a method that is passed by its name is where it was written.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when the answers differ.</exception>
    /// <exception cref="ConjectureException">Thrown when both implementations throw for every input, so no result was compared.</exception>
    [OverloadResolutionPriority(TaskPriority)]
    public static Task ForAllEqual<T, TResult>(
        Strategy<T> strategy,
        Func<T, Task<TResult>> expected,
        Func<T, Task<TResult>> actual,
        IEqualityComparer<TResult>? comparer = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        return RunEqual(
            strategy, input => expected(input), input => actual(input), comparer, SettingsFor(expected, actual, settings), cancellationToken);
    }

    /// <summary>
    /// Checks that two asynchronous implementations give the same answers, such as old and new code after refactoring. Works like
    /// the overload without tasks.
    /// </summary>
    /// <remarks>
    /// Without a <paramref name="comparer"/>, collections are equal when their elements are. An <c>Equals</c> that someone wrote decides
    /// for its type. Other records and structs compare their fields, and other classes their public properties and fields.
    /// </remarks>
    /// <typeparam name="T">The type of the input.</typeparam>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="strategy">Strategy for the input. Both implementations get an equal input of their own, so they may change it.</param>
    /// <param name="expected">The implementation that is right, such as the old code.</param>
    /// <param name="actual">The implementation to check, such as the new code.</param>
    /// <param name="comparer">Decides whether two results are equal, for example when small differences don't matter.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="actual"/> or <paramref name="expected"/> applies, or else the defaults. A lambda is in the assembly of the test,
    /// and a method that is passed by its name is where it was written.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when the answers differ.</exception>
    /// <exception cref="ConjectureException">Thrown when both implementations throw for every input, so no result was compared.</exception>
    [OverloadResolutionPriority(ValueTaskPriority)]
    public static Task ForAllEqual<T, TResult>(
        Strategy<T> strategy,
        Func<T, ValueTask<TResult>> expected,
        Func<T, ValueTask<TResult>> actual,
        IEqualityComparer<TResult>? comparer = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        return RunEqual(
            strategy, input => expected(input), input => actual(input), comparer, SettingsFor(expected, actual, settings), cancellationToken);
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

    /// <summary>
    /// Finds race conditions. Runs random commands on two threads against one system, and checks that running the same
    /// commands one at a time, in some order, gives the same answers. A pass doesn't prove that there is no race.
    /// </summary>
    /// <typeparam name="TSystem">The type under test. It is disposed after each run if it can be.</typeparam>
    /// <typeparam name="TCommand">The type of a command.</typeparam>
    /// <param name="create">Makes a new system. Called many times for each example.</param>
    /// <param name="commands">Strategy for one command.</param>
    /// <param name="run">
    /// Runs a command and returns its answer, or <see langword="null"/> if it has none. An exception is an answer too, and
    /// so is what a returned task ends with. A command must not wait for another command.
    /// </param>
    /// <param name="maxSteps">The most commands in one example.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="run"/> applies, or else the defaults. The run fails if no command finishes within
    /// <see cref="ConjectureSettings.Deadline"/>, or within 10 seconds if there is none.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when a race condition is found.</exception>
    /// <example>
    /// <code>
    /// await Property.ForAllParallel(
    ///     () => new ConcurrentDictionary&lt;int, int&gt;(),
    ///     Strategy.Integers&lt;int&gt;(0, 3),
    ///     (dictionary, key) => dictionary.TryAdd(key, key));
    /// </code>
    /// </example>
    public static Task ForAllParallel<TSystem, TCommand>(
        Func<TSystem> create,
        Strategy<TCommand> commands,
        Func<TSystem, TCommand, object?> run,
        int maxSteps = 10,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(run);
        return RunParallel(create, commands, run, maxSteps, SettingsFor(run, settings), cancellationToken);
    }

    /// <summary>
    /// Finds race conditions in a system that needs <see langword="await"/>, such as a service or a database. Works like
    /// the other overload.
    /// </summary>
    /// <typeparam name="TSystem">The type under test. It is disposed after each run if it can be.</typeparam>
    /// <typeparam name="TCommand">The type of a command.</typeparam>
    /// <param name="create">Makes a new system, or resets a shared one. Called many times for each example.</param>
    /// <param name="commands">Strategy for one command.</param>
    /// <param name="run">
    /// Runs a command and returns its answer, or <see langword="null"/> if it has none. An exception is an answer too.
    /// A command must not wait for another command.
    /// </param>
    /// <param name="maxSteps">The most commands in one example.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="run"/> applies, or else the defaults. The run fails if no command finishes within
    /// <see cref="ConjectureSettings.Deadline"/>, or within 10 seconds if there is none.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled. Also passed to the functions.</param>
    /// <exception cref="PropertyFailedException">Thrown when a race condition is found.</exception>
    public static Task ForAllParallel<TSystem, TCommand>(
        Func<CancellationToken, Task<TSystem>> create,
        Strategy<TCommand> commands,
        Func<TSystem, TCommand, CancellationToken, Task<object?>> run,
        int maxSteps = 10,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(run);

        // Each command has a thread of its own, so waiting for the task blocks nobody else.
        return RunParallel(
            () => create(cancellationToken).GetAwaiter().GetResult(),
            commands,
            (system, command) => run(system, command, cancellationToken),
            maxSteps,
            SettingsFor(run, settings),
            cancellationToken);
    }

    /// <summary>
    /// Checks that a method doesn't get slow too fast as its input grows, and doesn't overflow the stack. Runs it with arrays of up to
    /// about 260,000 items: random, sorted, sorted backwards and equal ones, and ones that repeat a part of a small input that was slow.
    /// </summary>
    /// <remarks>
    /// Only the time that the processor works on the thread of <paramref name="run"/> counts. Waiting and other threads don't, so it can't test
    /// asynchronous or parallel code. A pass doesn't prove that no input is slow.
    /// </remarks>
    /// <typeparam name="T">The type of an item.</typeparam>
    /// <param name="items">Strategy for one item.</param>
    /// <param name="run">
    /// Runs the method. Called many times, each time with a new array that it may change. A LINQ query must be read to its end here.
    /// </param>
    /// <param name="limit">How fast the time may grow.</param>
    /// <param name="options">Options for this run, such as <c>new() { AllowDeepCalls = true }</c>. When <see langword="null"/>, the defaults apply.</param>
    /// <param name="cancellationToken">Stops the search between two runs when cancelled.</param>
    /// <exception cref="PropertyFailedException">
    /// Thrown when the time grows too fast, when a long input would overflow the stack, when a call takes longer than
    /// 30 seconds, or when <paramref name="run"/> throws.
    /// </exception>
    /// <example>
    /// <code>
    /// await Property.ForAllSizes(Strategy.Integers&lt;int&gt;(), numbers => RemoveDuplicates(numbers), Growth.Linear);
    /// </code>
    /// </example>
    public static Task ForAllSizes<T>(
        Strategy<T> items,
        Action<T[]> run,
        Growth limit = Growth.Linear,
        GrowthOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        CheckSizes(run, limit);
        return RunSizes(items, static items => items, run, limit, options ?? new(), cancellationToken);
    }

    /// <summary>
    /// Checks that a method doesn't get slow too fast as its input grows, and doesn't overflow the stack, for an input that
    /// isn't an array, such as a tree or a graph.
    /// Conjecture makes the arrays as the overload without <paramref name="create"/> does, so it also searches for the ones that give
    /// a slow input.
    /// </summary>
    /// <remarks>
    /// Only the time that the processor works on the thread of <paramref name="run"/> counts, and the time of <paramref name="create"/>
    /// doesn't. A pass doesn't prove that no input is slow.
    /// </remarks>
    /// <typeparam name="TItem">The type of an item.</typeparam>
    /// <typeparam name="TInput">The type of the input, such as a tree.</typeparam>
    /// <param name="items">Strategy for one item.</param>
    /// <param name="create">Makes the input from an array of items, with about as many parts as there are items. Called before each run.</param>
    /// <param name="run">Runs the method. Each time, it gets a new input that it may change. A LINQ query must be read to its end here.</param>
    /// <param name="limit">How fast the time may grow, compared with the number of items.</param>
    /// <param name="options">Options for this run, such as <c>new() { AllowDeepCalls = true }</c>. When <see langword="null"/>, the defaults apply.</param>
    /// <param name="cancellationToken">Stops the search between two runs when cancelled.</param>
    /// <exception cref="PropertyFailedException">
    /// Thrown when the time grows too fast, when a long input would overflow the stack, when a call takes longer than
    /// 30 seconds, or when <paramref name="create"/> or <paramref name="run"/> throws.
    /// </exception>
    /// <example>
    /// <code>
    /// await Property.ForAllSizes(Strategy.Integers&lt;int&gt;(), numbers => SearchTree.From(numbers), tree => tree.ToText());
    /// </code>
    /// </example>
    public static Task ForAllSizes<TItem, TInput>(
        Strategy<TItem> items,
        Func<TItem[], TInput> create,
        Action<TInput> run,
        Growth limit = Growth.Linear,
        GrowthOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(create);
        CheckSizes(run, limit);
        return RunSizes(items, create, run, limit, options ?? new(), cancellationToken);
    }

    /// <summary>
    /// Checks that a method doesn't get slow too fast as its input grows, and doesn't overflow the stack, for an input that
    /// the test makes in a given size, such as a deep tree. Tries sizes from 12 up to about 260,000.
    /// </summary>
    /// <remarks>
    /// Only the time that the processor works on the thread of <paramref name="run"/> counts, and the time of <paramref name="create"/>
    /// doesn't. Tests only the kind of input that <paramref name="create"/> makes. To search for the slow kinds, use the overload with
    /// a strategy.
    /// </remarks>
    /// <typeparam name="TInput">The type of the input, such as a tree.</typeparam>
    /// <param name="create">
    /// Makes an input with about the given number of parts, such as the nodes of a tree. Called before each run. The number must not be
    /// the depth of a full tree, because each level would double the work.
    /// </param>
    /// <param name="run">Runs the method. Each time, it gets a new input that it may change. A LINQ query must be read to its end here.</param>
    /// <param name="limit">How fast the time may grow, compared with the size.</param>
    /// <param name="options">
    /// Options for this run, such as <c>new() { AllowDeepCalls = true }</c>. When <see langword="null"/>, the defaults apply. Nothing is
    /// random here, so <see cref="GrowthOptions.Seed"/> and <see cref="GrowthOptions.UseCodeConstants"/> must not be set.
    /// </param>
    /// <param name="cancellationToken">Stops the check between two runs when cancelled.</param>
    /// <exception cref="PropertyFailedException">
    /// Thrown when the time grows too fast, when a long input would overflow the stack, when a call takes longer than
    /// 30 seconds, or when <paramref name="create"/> or <paramref name="run"/> throws.
    /// </exception>
    /// <example>
    /// <code>
    /// await Property.ForAllSizes(size => MakeDeepTree(size), tree => tree.ToText());
    /// </code>
    /// </example>
    public static Task ForAllSizes<TInput>(
        Func<int, TInput> create,
        Action<TInput> run,
        Growth limit = Growth.Linear,
        GrowthOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(create);
        CheckSizes(run, limit);
        if (options is { Seed: not null } or { UseCodeConstants: not null })
        {
            throw new ArgumentException("Seed and UseCodeConstants need a strategy for the items. Here the test makes the input itself, and nothing is random.", nameof(options));
        }

        options ??= new();
        RunWatch<int> watch = new((size, _) => GrowthRun.Prepare(size, () => create(size), run, static () => null));
        GrowthMeter<int> meter = new(watch.Prepare, GrowthReport.HighestPower(limit));
        return RunSizes(
            meter,
            watch,
            () => FindTooFast(meter, cancellationToken),
            call => Task.FromResult(GrowthReport.FormatHang(call, options.CallTimeLimit, input: null, part: null, partLimit: default, seed: null)),
            limit,
            options,
            seed: null,
            SettingsFor(run, null).Logger,
            cancellationToken);
    }

    /// <summary>
    /// Checks that code cleans up after an exception or a cancellation. Runs <paramref name="test"/> without a fault, and then once for each
    /// call to a wrapped object, with a fault at that call.
    /// </summary>
    /// <remarks>
    /// Also fails when an object that a wrapped one returned isn't disposed after a fault, and when a run doesn't end. Of more than 100 calls,
    /// not every one fails. A pass doesn't cover two faults in one run.
    /// </remarks>
    /// <param name="test">
    /// Makes the objects, runs the code under test with <c>faults.Run</c>, and checks what must be true afterwards. Runs many times, so it
    /// must make everything anew and not change generated values.
    /// </param>
    /// <param name="options">What can go wrong. When <see langword="null"/>, the defaults of <see cref="FaultOptions"/> apply.</param>
    /// <param name="cancellationToken">Stops the check between two runs when cancelled. The test gets <see cref="Faults.CancellationToken"/> instead.</param>
    /// <exception cref="PropertyFailedException">Thrown when the test fails after a fault.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no call could fail, so nothing was tested, or when the test doesn't wait for <c>faults.Run</c>. Inside another property,
    /// an example without such a call is fine, but not if every example is.
    /// </exception>
    /// <example>
    /// <code>
    /// await Property.ForAllFaults(async faults =>
    /// {
    ///     FakeStore store = new();
    ///     OrderService service = new(faults.Wrap&lt;IStore&gt;(store));
    ///     var saved = await faults.Run(() => service.Save(orders, faults.CancellationToken));
    ///     Assert.Equal(saved ? orders.Count : 0, store.Count);
    /// });
    /// </code>
    /// </example>
    [OverloadResolutionPriority(TaskPriority)]
    public static Task ForAllFaults(
        Func<Faults, Task> test,
        FaultOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(test);
        return RunFaults(test, options, cancellationToken);
    }

    /// <summary>
    /// Checks that code cleans up after an exception or a cancellation. Runs <paramref name="test"/> without a fault, and then once for each
    /// call to a wrapped object, with a fault at that call.
    /// </summary>
    /// <remarks>
    /// Also fails when an object that a wrapped one returned isn't disposed after a fault, and when a run doesn't end. Of more than 100 calls,
    /// not every one fails. A pass doesn't cover two faults in one run.
    /// </remarks>
    /// <param name="test">
    /// Makes the objects, runs the code under test with <c>faults.Run</c>, and checks what must be true afterwards. Runs many times, so it
    /// must make everything anew and not change generated values.
    /// </param>
    /// <param name="options">What can go wrong. When <see langword="null"/>, the defaults of <see cref="FaultOptions"/> apply.</param>
    /// <param name="cancellationToken">Stops the check between two runs when cancelled. The test gets <see cref="Faults.CancellationToken"/> instead.</param>
    /// <exception cref="PropertyFailedException">Thrown when the test fails after a fault.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no call could fail, so nothing was tested, or when the test doesn't wait for <c>faults.Run</c>. Inside another property,
    /// an example without such a call is fine, but not if every example is.
    /// </exception>
    [OverloadResolutionPriority(ValueTaskPriority)]
    public static Task ForAllFaults(
        Func<Faults, ValueTask> test,
        FaultOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(test);
        return RunFaults(faults => test(faults).AsTask(), options, cancellationToken);
    }

    /// <summary>
    /// Checks that code cleans up after an exception or a cancellation. Runs <paramref name="test"/> without a fault, and then once for each
    /// call to a wrapped object, with a fault at that call.
    /// </summary>
    /// <remarks>
    /// Also fails when an object that a wrapped one returned isn't disposed after a fault, and when a run doesn't end. Of more than 100 calls,
    /// not every one fails. A pass doesn't cover two faults in one run.
    /// </remarks>
    /// <param name="test">
    /// Makes the objects, runs the code under test with <c>faults.Run</c>, and checks what must be true afterwards. Runs many times, so it
    /// must make everything anew and not change generated values.
    /// </param>
    /// <param name="options">What can go wrong. When <see langword="null"/>, the defaults of <see cref="FaultOptions"/> apply.</param>
    /// <param name="cancellationToken">Stops the check between two runs when cancelled. The test gets <see cref="Faults.CancellationToken"/> instead.</param>
    /// <exception cref="PropertyFailedException">Thrown when the test fails after a fault.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no call could fail, so nothing was tested, or when the test doesn't wait for <c>faults.Run</c>. Inside another property,
    /// an example without such a call is fine, but not if every example is.
    /// </exception>
    public static Task ForAllFaults(
        Action<Faults> test,
        FaultOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(test);
        return RunFaults(faults =>
        {
            test(faults);
            return Task.CompletedTask;
        }, options, cancellationToken);
    }

    /// <summary>Async to report every failure through the task, as the other methods do.</summary>
    private static async Task RunFaults(Func<Faults, Task> test, FaultOptions? options, CancellationToken cancellationToken)
    {
        const FaultKinds all = FaultKinds.Exceptions | FaultKinds.Cancellation | FaultKinds.LostAnswers;
        options ??= new();
        if (options.Kinds == 0 || (options.Kinds & ~all) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Kinds, "Kinds must be one or more values of FaultKinds.");
        }

        FaultRunner runner = new(
            test, options.Exception ?? (static () => new IOException("Thrown by Property.ForAllFaults.")), options.Kinds, cancellationToken);
        var hadCalls = await runner.Run();

        // An example can be fine without a call, such as an empty list. The other examples then have to have one.
        if (CurrentExample.Data.Value is { } example)
        {
            example.AddFaultTest(hadCalls);
        }
        else if (!hadCalls)
        {
            throw new ConjectureException(FaultRunner.NothingTested);
        }
    }

    /// <summary>
    /// Checks that a type follows the rules of the .NET interfaces that it implements, which the compiler can't check. Equal values need equal
    /// hash codes, for example, and <c>TryParse</c> must not throw.
    /// </summary>
    /// <remarks>
    /// Knows <see cref="IEquatable{T}"/>, <see cref="IComparable{T}"/>, <see cref="IParsable{TSelf}"/>, <see cref="ISpanParsable{TSelf}"/>,
    /// <see cref="IUtf8SpanParsable{TSelf}"/>, <see cref="ISpanFormattable"/> and <see cref="IUtf8SpanFormattable"/>, and the operators that
    /// belong to them. A type that only overrides <see cref="object.Equals(object)"/> is checked too. Texts are written and read with the
    /// invariant culture. A value that contains NaN isn't compared.
    /// </remarks>
    /// <typeparam name="T">The type to check.</typeparam>
    /// <param name="strategy">Strategy for one value. Conjecture also makes values that are equal, or that only differ in the case of letters.</param>
    /// <param name="except">The rules that the type breaks on purpose.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <typeparamref name="T"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when a value breaks a rule.</exception>
    /// <exception cref="ArgumentException">Thrown when <typeparamref name="T"/> has none of the interfaces, so there is nothing to check.</exception>
    /// <example>
    /// <code>
    /// await Property.ForAllInterfaceRules(Strategy.For&lt;OrderId&gt;());
    /// </code>
    /// </example>
    [RequiresUnreferencedCode("Looks for the interfaces and operators of a type, which may be trimmed.")]
    [RequiresDynamicCode("Uses MakeGenericMethod to call the static members of interfaces.")]
    public static Task ForAllInterfaceRules<T>(
        Strategy<T> strategy,
        InterfaceRules except = InterfaceRules.None,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(strategy);
        var rules = InterfaceRule.FindFor<T>(except);
        settings = SettingsResolver.Resolve(settings, typeof(T).Assembly) with { Test = ValueDisplay.IsFrameworkType(typeof(T)) ? null : typeof(T) };
        return RunInterfaceRules(new InterfaceRuleRunner<T>(strategy, rules, InterfaceRule.ReadsText<T>()), settings, cancellationToken);
    }

    /// <summary>Async to report every failure through the task, as the other methods do.</summary>
    private static async Task RunInterfaceRules<T>(InterfaceRuleRunner<T> runner, ConjectureSettings settings, CancellationToken cancellationToken)
        where T : notnull
    {
        // The values are made from each other, so changing one of them alone explains nothing.
        var result = await RunExamples(
            runner.Run,
            settings with { ExplainFailures = false },
            (nodes, seed) => CounterexampleFormatter.FormatExample(runner.Replay(nodes, valueCount: 3), seed, hasAttribute: false),
            cancellationToken);
        if (!result.Passed)
        {
            throw new PropertyFailedException(
                CounterexampleFormatter.FormatAll(result, runner.FormatFailure), AnswersDifferException.FindThrown(result.Failure!));
        }
    }

    private static GrowthResult<int>? FindTooFast(GrowthMeter<int> meter, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        meter.WarmUp(GrowthMeter<int>.SmallestSize, GrowthMeter<int>.SmallestSize);
        return meter.MeasureTooFast(new(null, static size => size), cancellationToken);
    }

    private static void CheckSizes<TInput>(Action<TInput> run, Growth limit)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (!Enum.IsDefined(limit))
        {
            throw new ArgumentOutOfRangeException(nameof(limit), limit, "Must be Growth.Linear or Growth.Quadratic.");
        }

        if (run.Method.IsDefined(typeof(AsyncStateMachineAttribute), inherit: false))
        {
            throw new ArgumentException("Must not be async, because the time of asynchronous code can't be measured.", nameof(run));
        }
    }

    private static Task RunSizes<TItem, TInput>(
        Strategy<TItem> items,
        Func<TItem[], TInput> create,
        Action<TInput> run,
        Growth limit,
        GrowthOptions options,
        CancellationToken cancellationToken)
    {
        var settings = SettingsFor(run, null);
        settings = settings with { UseCodeConstants = options.UseCodeConstants ?? settings.UseCodeConstants };
        var seed = options.Seed ?? settings.Seed ?? (ulong)Random.Shared.NextInt64();

        // The method may change its array, so each run gets a copy.
        RunWatch<TItem[]> watch = new(Prepare);
        GrowthMeter<TItem[]> meter = new(watch.Prepare, GrowthReport.HighestPower(limit)) { Split = GrowthCheck<TItem>.Split };
        GrowthCheck<TItem> check = new(items, meter, seed, settings.FindConstants());
        return RunSizes(meter, watch, () => check.FindTooFast(cancellationToken), DescribeHang, limit, options, seed, settings.Logger, cancellationToken);

        Action Prepare(int size, TItem[] input)
        {
            return GrowthRun.Prepare(size, () => create([.. input]), run, () => ValueDisplay.Format(input));
        }

        async Task<string> DescribeHang(WatchedCall<TItem[]> call)
        {
            // Small inputs come first, so a part takes far less than a second unless it hangs too.
            var partLimit = options.CallTimeLimit / 10;
            var harmless = watch.LastEnded?.Input ?? [];
            var part = await new HangSearch<TItem>(Prepare, partLimit).FindPart(call.Input, harmless, cancellationToken);
            return GrowthReport.FormatHang(call, options.CallTimeLimit, call.Input, part, partLimit, seed);
        }
    }

    /// <summary>Async to report every failure through the task, as the other methods do.</summary>
    private static async Task RunSizes<TInput>(
        GrowthMeter<TInput> meter,
        RunWatch<TInput> watch,
        Func<GrowthResult<TInput>?> findTooFast,
        Func<WatchedCall<TInput>, Task<string>> describeHang,
        Growth limit,
        GrowthOptions options,
        ulong? seed,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (CurrentExample.Data.Value is { } example)
        {
            example.MeasuresTime = true;
        }

        try
        {
            GrowthResult<TInput>? result = null;
            DepthResult<TInput>? depth = null;
            var work = LargeStack.Run(() =>
            {
                meter.WatchStack(StackDepth.WatchHere(LargeStack.Bytes64));
                result = findTooFast();
                depth = result is null && !options.AllowDeepCalls ? meter.FindTooDeep(cancellationToken) : null;
            });
            if (await watch.WaitFor(work, options.CallTimeLimit, cancellationToken) is { } hanging)
            {
                throw new PropertyFailedException(await describeHang(hanging), null) { IsHanging = true };
            }

            if (result is not null || depth is not null)
            {
                throw new PropertyFailedException(
                    result is not null ? GrowthReport.Format(result, limit, seed) : GrowthReport.Format(depth!, seed), null);
            }

            // Inside another property, it runs for each example.
            if (CurrentExample.Data.Value is null && logger.IsEnabled(LogLevel.Information))
            {
                Log.Tested(logger, GrowthReport.FormatPassed(meter.Tried.Max(static input => input.Size), limit, seed));
            }
        }
        catch (RunFailedException e)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new PropertyFailedException(GrowthReport.FormatException(e, seed), e.InnerException);
        }
    }

    private static async Task RunParallel<TSystem, TCommand>(
        Func<TSystem> create,
        Strategy<TCommand> commands,
        Func<TSystem, TCommand, object?> run,
        int maxSteps,
        ConjectureSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSteps, 2);

        using ParallelRunner<TSystem, TCommand> runner = new(
            create, commands, run, maxSteps, settings.Deadline ?? TimeSpan.FromSeconds(10), cancellationToken);

        // An example runs its commands many times, so the runner applies the deadline to each command instead, and a memory limit says nothing.
        // A race doesn't show in every run, so one run can't tell which other values fail, or whether two failures are the same bug.
        var result = await RunExamples(runner.Run, settings with { Deadline = null, MemoryLimitMegabytes = null, ExplainFailures = false, ReportMultipleBugs = false }, runner.DescribeExample, cancellationToken);
        if (!result.Passed)
        {
            // The message says everything that the exception for a race does.
            throw new PropertyFailedException(
                ParallelRunner<TSystem, TCommand>.FormatFailure(result), result.Failure is RaceFoundException ? null : result.Failure);
        }

        if (runner.OnlyException is { } exception)
        {
            throw new ConjectureException(
                $"Every command threw an exception, so nothing was tested. The last one was {exception.GetType().FullName}: {exception.Message}");
        }
    }

    private static ConjectureSettings SettingsFor(Delegate assertion, ConjectureSettings? settings)
    {
        return SettingsResolver.Resolve(settings, assertion.Method.Module.Assembly) with { Test = assertion.Method };
    }

    private static ConjectureSettings SettingsFor(Delegate expected, Delegate actual, ConjectureSettings? settings)
    {
        MethodInfo[] methods = [actual.Method, expected.Method];
        settings = SettingsResolver.Resolve(settings, methods.Select(static method => method.Module.Assembly));

        // A method of .NET can be the right implementation, but its code has nothing to do with the project.
        var tests = methods.Where(static method => method.DeclaringType is not { } type || !ValueDisplay.IsFrameworkType(type)).ToList();
        return settings with { Test = tests.ElementAtOrDefault(0), OtherTest = tests.ElementAtOrDefault(1) };
    }

    private static async Task RunEqual<T, TResult>(
        Strategy<T> strategy,
        Func<T, object?> expected,
        Func<T, object?> actual,
        IEqualityComparer<TResult>? comparer,
        ConjectureSettings settings,
        CancellationToken cancellationToken)
    {
        ImplementationComparer<T> implementations = new(
            expected, actual, comparer is null ? null : (left, right) => comparer.Equals((TResult?)left, (TResult?)right));
        var result = await RunValues(
            strategy,
            (data, value) => implementations.Compare(value, strategy.Generate(ConjectureData.ForRecord(data.IRNodes))),
            settings,
            cancellationToken);
        if (!result.Passed)
        {
            var message = CounterexampleFormatter.FormatAll(result, failure => failure.Failure is AnswersDifferException different
                ? $"{FormatFailure(failure, strategy)}{Environment.NewLine}{different.Message}"
                : FormatFailure(failure, strategy));
            throw new PropertyFailedException(message, AnswersDifferException.FindThrown(result.Failure!));
        }

        if (implementations.OnlyException is { } exception)
        {
            throw new ConjectureException(
                "Both implementations threw an exception for every input, so no result was compared. Use a strategy that also makes valid input. "
                + $"The last exception was {exception.GetType().FullName}: {exception.Message}");
        }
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