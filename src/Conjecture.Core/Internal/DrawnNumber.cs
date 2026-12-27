// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>What a number stands for, so that a start and a length can be added.</summary>
internal enum DrawnKind
{
    /// <summary>An integer. It can be a position, or a count of something, such as days or minutes.</summary>
    Count,

    /// <summary>A date, in days.</summary>
    Day,

    /// <summary>A date with a time, or a time of day, in ticks.</summary>
    Moment,

    /// <summary>A length of time, in ticks.</summary>
    Duration,
}

/// <summary>A number that a strategy made, and the index of its node.</summary>
internal readonly record struct DrawnNumber(int Node, DrawnKind Kind, long Value);