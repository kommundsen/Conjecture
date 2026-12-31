// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Diagnostics;
using System.Runtime.ExceptionServices;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture.Internal;

internal static class Shrinker
{
    // The ones that remove the most for a call come first.
    private static readonly IShrinkPass[][] PassTiers =
    [

        // Setting a wide character to zero makes the string shorter. If the bug needs its length, no block with one can be set to zero.
        [new DeleteElementsPass(), new SplitWideCharactersPass(), new ZeroBlocksPass(), new SimplerCharactersPass(), new ReplaceWideCharactersPass(), new UseInnerValuePass()],
        [new FloatSimplificationPass(), new CloseValuesPass(), new IntegerReductionPass(), new EqualValuesPass(), new BlockSwappingPass()],
        [
            new IntervalDeletionPass(), new DeleteBlocksPass(), new LowerCountPass(), new DeleteFromLoopsPass(), new LowerLimitPass(),
            new PeriodLengthPass(), new RedistributionPass(), new LexMinimizePass(), new StringAwarePass(), new NumericAwareShrinkPass(), new DeleteCommandPairsPass(),
        ],
    ];

    internal static Task<(IReadOnlyList<IRNode> Nodes, int ShrinkCount)> ShrinkAsync(
        IReadOnlyList<IRNode> nodes,
        Func<IReadOnlyList<IRNode>, ValueTask<Status>> isInteresting)
    {
        return ShrinkAsync(nodes, isInteresting, NullLogger.Instance);
    }

    internal static async Task<(IReadOnlyList<IRNode> Nodes, int ShrinkCount)> ShrinkAsync(
        IReadOnlyList<IRNode> nodes,
        Func<IReadOnlyList<IRNode>, ValueTask<Status>> isInteresting,
        ILogger logger)
    {
        ShrinkState state = new(nodes, isInteresting);
        await ShrinkAsync(state, logger);
        if (state.Error is { } error)
        {
            // This result has no place for it.
            ExceptionDispatchInfo.Throw(error);
        }

        return (state.Nodes, state.ShrinkCount);
    }

    /// <summary>Shrinks until nothing gets smaller. Returns <see langword="false"/> if the time was up before that.</summary>
    internal static async Task<bool> ShrinkAsync(ShrinkState state, ILogger logger)
    {
        Log.ShrinkingStarted(logger, state.Nodes.Count);
        var sw = Stopwatch.StartNew();

        var finished = true;
        try
        {
            // This runs the test, which is a waste of time without values.
            if (state.Nodes.Count > 0)
            {
                await state.FindCollections();
            }

            while (await RunPasses(state, logger))
            {
            }
        }
        catch (ShrinkTimeLimitException)
        {
            finished = false;
        }

        sw.Stop();
        Instruments.ShrinkReductionsTotal.Add(state.ShrinkCount);
        Log.ShrinkingCompleted(logger, state.Nodes.Count, state.ShrinkCount, sw.Elapsed.TotalMilliseconds);
        return finished;
    }

    /// <summary>Runs tier after tier, up to the first one that makes progress. After that, the cheap ones are worth another try.</summary>
    private static async Task<bool> RunPasses(ShrinkState state, ILogger logger)
    {
        foreach (var tier in PassTiers)
        {
            var progress = false;
            foreach (var pass in tier)
            {
                var madeProgress = await RunPass(pass, state, logger);
                progress |= madeProgress;
                Instruments.ShrinkPassesTotal.Add(1, new KeyValuePair<string, object?>("pass_name", pass.PassName));
                Log.ShrinkPassProgress(logger, pass.PassName, madeProgress);
            }

            if (progress)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Runs one pass. A bug in it must not hide the failing example, so then the other passes go on from what it found.</summary>
    private static async Task<bool> RunPass(IShrinkPass pass, ShrinkState state, ILogger logger)
    {
        var before = state.ShrinkCount;
        try
        {
            return await pass.TryReduce(state);
        }
        catch (Exception ex) when (ex is not ShrinkTimeLimitException)
        {
            state.Error ??= ex;
            Log.ShrinkPassFailed(logger, pass.PassName, ex);
            return state.ShrinkCount > before;
        }
    }
}