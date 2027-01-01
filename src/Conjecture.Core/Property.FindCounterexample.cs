// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

using Conjecture.Internal;

namespace Conjecture;

public static partial class Property
{
    /// <summary>
    /// Looks for a value that <paramref name="assertion"/> fails for, and returns the smallest one. Use it when code needs the value. In
    /// a test, <c>Property.ForAll</c> is simpler, because it fails the test with a message.
    /// </summary>
    /// <remarks>
    /// It looks for one bug and doesn't explain the failure, whatever <see cref="ConjectureSettings.ReportMultipleBugs"/> and
    /// <see cref="ConjectureSettings.ExplainFailures"/> say.
    /// </remarks>
    /// <typeparam name="T">The type of value under test.</typeparam>
    /// <param name="strategy">Strategy used to generate the values.</param>
    /// <param name="assertion">What should be true for each value. Throws to fail.</param>
    /// <param name="onFound">
    /// Gets the first counterexample as soon as it is found, and then each smaller one. The search waits for it, and ends with its
    /// exception if it throws.
    /// </param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="assertion"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the search when cancelled. If there is a counterexample by then, the smallest one so far is returned.
    /// </param>
    /// <returns>The smallest counterexample, or <see langword="null"/> if none was found. That doesn't prove that there is none.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the search is cancelled before it found a counterexample.</exception>
    /// <exception cref="PropertyFailedException">Thrown when <paramref name="strategy"/> fails to make a value.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no counterexample was found, and an example takes longer than the deadline, nearly every example is rejected or a
    /// label comes up too rarely.
    /// </exception>
    /// <example>
    /// <code>
    /// var found = await Property.FindCounterexample(Strategy.Integers&lt;int&gt;(), n => Math.Abs(n) >= 0);
    /// Console.WriteLine(found?.Value);
    /// </code>
    /// </example>
    public static Task<Counterexample<T>?> FindCounterexample<T>(
        Strategy<T> strategy,
        Action<T> assertion,
        Action<Counterexample<T>>? onFound = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        return Find(strategy, AsCheck(assertion), onFound, SettingsFor(assertion, settings), cancellationToken);
    }

    /// <summary>Looks for a value that <paramref name="assertion"/> fails for, and returns the smallest one.</summary>
    /// <typeparam name="T">The type of value under test.</typeparam>
    /// <param name="strategy">Strategy used to generate the values.</param>
    /// <param name="assertion">What should be true for each value. Returns <see langword="false"/> or throws to fail.</param>
    /// <param name="onFound">
    /// Gets the first counterexample as soon as it is found, and then each smaller one. The search waits for it, and ends with its
    /// exception if it throws.
    /// </param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="assertion"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the search when cancelled. If there is a counterexample by then, the smallest one so far is returned.
    /// </param>
    /// <returns>The smallest counterexample, or <see langword="null"/> if none was found. That doesn't prove that there is none.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the search is cancelled before it found a counterexample.</exception>
    /// <exception cref="PropertyFailedException">Thrown when <paramref name="strategy"/> fails to make a value.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no counterexample was found, and an example takes longer than the deadline, nearly every example is rejected or a
    /// label comes up too rarely.
    /// </exception>
    public static Task<Counterexample<T>?> FindCounterexample<T>(
        Strategy<T> strategy,
        Func<T, bool> assertion,
        Action<Counterexample<T>>? onFound = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        return Find(strategy, AsCheck(assertion), onFound, SettingsFor(assertion, settings), cancellationToken);
    }

    /// <summary>Looks for a value that <paramref name="assertion"/> fails for, and returns the smallest one.</summary>
    /// <typeparam name="T">The type of value under test.</typeparam>
    /// <param name="strategy">Strategy used to generate the values.</param>
    /// <param name="assertion">What should be true for each value. Throws to fail.</param>
    /// <param name="onFound">
    /// Gets the first counterexample as soon as it is found, and then each smaller one. The search waits for it, and ends with its
    /// exception if it throws.
    /// </param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="assertion"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the search when cancelled. If there is a counterexample by then, the smallest one so far is returned.
    /// </param>
    /// <returns>The smallest counterexample, or <see langword="null"/> if none was found. That doesn't prove that there is none.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the search is cancelled before it found a counterexample.</exception>
    /// <exception cref="PropertyFailedException">Thrown when <paramref name="strategy"/> fails to make a value.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no counterexample was found, and an example takes longer than the deadline, nearly every example is rejected or a
    /// label comes up too rarely.
    /// </exception>
    [OverloadResolutionPriority(TaskPriority)]
    public static Task<Counterexample<T>?> FindCounterexample<T>(
        Strategy<T> strategy,
        Func<T, Task> assertion,
        Action<Counterexample<T>>? onFound = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        return Find(strategy, AsCheck(assertion), onFound, SettingsFor(assertion, settings), cancellationToken);
    }

    /// <summary>Looks for a value that <paramref name="assertion"/> fails for, and returns the smallest one.</summary>
    /// <typeparam name="T">The type of value under test.</typeparam>
    /// <param name="strategy">Strategy used to generate the values.</param>
    /// <param name="assertion">What should be true for each value. Returns <see langword="false"/> or throws to fail.</param>
    /// <param name="onFound">
    /// Gets the first counterexample as soon as it is found, and then each smaller one. The search waits for it, and ends with its
    /// exception if it throws.
    /// </param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="assertion"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the search when cancelled. If there is a counterexample by then, the smallest one so far is returned.
    /// </param>
    /// <returns>The smallest counterexample, or <see langword="null"/> if none was found. That doesn't prove that there is none.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the search is cancelled before it found a counterexample.</exception>
    /// <exception cref="PropertyFailedException">Thrown when <paramref name="strategy"/> fails to make a value.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no counterexample was found, and an example takes longer than the deadline, nearly every example is rejected or a
    /// label comes up too rarely.
    /// </exception>
    [OverloadResolutionPriority(TaskPriority)]
    public static Task<Counterexample<T>?> FindCounterexample<T>(
        Strategy<T> strategy,
        Func<T, Task<bool>> assertion,
        Action<Counterexample<T>>? onFound = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        return Find(strategy, AsCheck(assertion), onFound, SettingsFor(assertion, settings), cancellationToken);
    }

    /// <summary>Looks for a value that <paramref name="assertion"/> fails for, and returns the smallest one.</summary>
    /// <typeparam name="T">The type of value under test.</typeparam>
    /// <param name="strategy">Strategy used to generate the values.</param>
    /// <param name="assertion">What should be true for each value. Throws to fail.</param>
    /// <param name="onFound">
    /// Gets the first counterexample as soon as it is found, and then each smaller one. The search waits for it, and ends with its
    /// exception if it throws.
    /// </param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="assertion"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the search when cancelled. If there is a counterexample by then, the smallest one so far is returned.
    /// </param>
    /// <returns>The smallest counterexample, or <see langword="null"/> if none was found. That doesn't prove that there is none.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the search is cancelled before it found a counterexample.</exception>
    /// <exception cref="PropertyFailedException">Thrown when <paramref name="strategy"/> fails to make a value.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no counterexample was found, and an example takes longer than the deadline, nearly every example is rejected or a
    /// label comes up too rarely.
    /// </exception>
    [OverloadResolutionPriority(ValueTaskPriority)]
    public static Task<Counterexample<T>?> FindCounterexample<T>(
        Strategy<T> strategy,
        Func<T, ValueTask> assertion,
        Action<Counterexample<T>>? onFound = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        return Find(strategy, AsCheck(assertion), onFound, SettingsFor(assertion, settings), cancellationToken);
    }

    /// <summary>Looks for a value that <paramref name="assertion"/> fails for, and returns the smallest one.</summary>
    /// <typeparam name="T">The type of value under test.</typeparam>
    /// <param name="strategy">Strategy used to generate the values.</param>
    /// <param name="assertion">What should be true for each value. Returns <see langword="false"/> or throws to fail.</param>
    /// <param name="onFound">
    /// Gets the first counterexample as soon as it is found, and then each smaller one. The search waits for it, and ends with its
    /// exception if it throws.
    /// </param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="assertion"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the search when cancelled. If there is a counterexample by then, the smallest one so far is returned.
    /// </param>
    /// <returns>The smallest counterexample, or <see langword="null"/> if none was found. That doesn't prove that there is none.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the search is cancelled before it found a counterexample.</exception>
    /// <exception cref="PropertyFailedException">Thrown when <paramref name="strategy"/> fails to make a value.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no counterexample was found, and an example takes longer than the deadline, nearly every example is rejected or a
    /// label comes up too rarely.
    /// </exception>
    [OverloadResolutionPriority(ValueTaskPriority)]
    public static Task<Counterexample<T>?> FindCounterexample<T>(
        Strategy<T> strategy,
        Func<T, ValueTask<bool>> assertion,
        Action<Counterexample<T>>? onFound = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        return Find(strategy, AsCheck(assertion), onFound, SettingsFor(assertion, settings), cancellationToken);
    }

    private static async Task<Counterexample<T>?> Find<T>(
        Strategy<T> strategy,
        Func<T, Task> assertion,
        Action<Counterexample<T>>? onFound,
        ConjectureSettings settings,
        CancellationToken cancellationToken)
    {
        var result = await RunValues(
            strategy,
            (_, value) => assertion(value),
            settings with { ReportMultipleBugs = false, ExplainFailures = false, OnCounterexample = onFound is null ? null : Report },
            keepsFailure: true,
            cancellationToken);
        return result.Passed
            ? null
            : ToCounterexample(result.Counterexample!, result.Failure!, result.WhyShrinkingStopped is null && result.ShrinkingError is null)
                ?? throw Failed(result, strategy);

        void Report(IReadOnlyList<IRNode> nodes, Exception failure)
        {
            if (ToCounterexample(nodes, failure, isFullyShrunk: false) is { } counterexample)
            {
                onFound(counterexample);
            }
        }

        // There is no value when making it is what failed.
        Counterexample<T>? ToCounterexample(IReadOnlyList<IRNode> nodes, Exception failure, bool isFullyShrunk)
        {
            var value = Replay(nodes, strategy)[0].Value;
            return value is FailedValue ? null : new((T)value, TestCaseHelper.IsReturnedFalse(failure) ? null : failure, isFullyShrunk);
        }
    }
}