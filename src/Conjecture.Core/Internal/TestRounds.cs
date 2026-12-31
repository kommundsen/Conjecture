// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture.Internal;

/// <summary>
/// What the rounds of one test share. A test has one round, or with <see cref="ConjectureSettings.Duration"/> as many as fit. Each
/// round is a normal run with a seed of its own, so that the seed of a failure also finds it without the duration.
/// </summary>
internal sealed class TestRounds(ConjectureSettings settings, TimeBudget budget)
{
    private readonly long started = Stopwatch.GetTimestamp();
    private SplittableRandom? laterSeeds;

    internal ExampleTally Tally { get; } = new(settings.LabelTimeLimit);

    internal long Rejected { get; set; }

    /// <summary>How many examples the search for a high score ran. <see cref="Tally"/> doesn't count them.</summary>
    internal long Targeted { get; set; }

    /// <summary>How many examples ran and passed, in all rounds.</summary>
    internal long PassedCount => Tally.ExampleCount + Targeted;

    internal bool IsTimed => settings.Duration is not null;

    internal bool IsFirst => laterSeeds is null;

    internal TimeSpan Elapsed => Stopwatch.GetElapsedTime(started);

    /// <summary>Whether to stop, even in the middle of a round. At least one example always runs.</summary>
    internal bool IsTimeUp => settings.Duration is { } duration && Tally.ExampleCount > 0 && Elapsed >= duration;

    /// <summary>Whether the time limit ended the test before it had tried everything it was asked to.</summary>
    internal bool IsCutShort { get; private set; }

    /// <summary>Only the first round writes progress, because thousands of rounds can follow.</summary>
    internal ILogger ProgressLogger => IsFirst ? settings.Logger : NullLogger.Instance;

    internal ulong Seed { get; private set; } = settings.Seed ?? (ulong)Random.Shared.NextInt64();

    /// <summary>Whether to stop because of the time limit. Only ask when there is more to do.</summary>
    internal bool StopsForLimit()
    {
        return IsCutShort |= budget.IsUsedUp;
    }

    /// <summary>Goes on to the next round if there is time for one.</summary>
    internal bool TryContinue()
    {
        if (!IsTimed || IsTimeUp)
        {
            return false;
        }

        if (StopsForLimit())
        {
            return false;
        }

        // The examples of the first round already use the numbers that follow from its seed itself.
        laterSeeds ??= new(~Seed);
        Seed = laterSeeds.NextUInt64();
        return true;
    }
}