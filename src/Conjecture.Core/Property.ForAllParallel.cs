// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

public static partial class Property
{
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
        var result = await RunExamples(runner.Run, settings with { Deadline = null, MemoryLimitMegabytes = null, ExplainFailures = false, ReportMultipleBugs = false }, runner.DescribeExample, keepsFailure: false, cancellationToken);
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
}