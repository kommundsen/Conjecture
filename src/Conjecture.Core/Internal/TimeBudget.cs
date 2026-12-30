// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

/// <summary>How much time a test has left before its <see cref="ConjectureSettings.TimeLimit"/>.</summary>
/// <param name="limit">The time for everything, or <see langword="null"/> for no limit.</param>
/// <param name="outer">The budget of the property that this one runs in, which it can't go past either.</param>
internal sealed class TimeBudget(TimeSpan? limit, TimeBudget? outer)
{
    private readonly long started = Stopwatch.GetTimestamp();

    internal bool IsInside => outer is not null;

    internal bool IsUsedUp => Left == TimeSpan.Zero;

    /// <summary>The time that is left, at least 0, or <see langword="null"/> without a limit.</summary>
    internal TimeSpan? Left
    {
        get
        {
            var own = limit - Stopwatch.GetElapsedTime(started);
            own = own < TimeSpan.Zero ? TimeSpan.Zero : own;
            var outerLeft = outer?.Left;
            return own is null || outerLeft < own ? outerLeft : own;
        }
    }

    /// <summary>Returns <paramref name="wanted"/>, or what is left if that is shorter.</summary>
    internal TimeSpan AtMost(TimeSpan wanted)
    {
        return Left is { } left && left < wanted ? left : wanted;
    }
}