// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

using Conjecture.Internal;

using Microsoft.Extensions.Logging;

namespace Conjecture;

public static partial class Property
{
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
}