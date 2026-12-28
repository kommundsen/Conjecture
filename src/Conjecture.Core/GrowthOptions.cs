// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>Options for <c>Property.ForAllSizes</c>.</summary>
public sealed class GrowthOptions
{
    /// <summary>
    /// Gets whether the calls of the method may get deeper with each item, as in a method that calls itself for each level of a tree. By
    /// default, that fails, because a deep input ends the process with a stack overflow. Set it to <see langword="true"/> when the input is
    /// never that deep.
    /// </summary>
    public bool AllowDeepCalls { get; init; }

    /// <summary>
    /// Gets the seed for the random items. When <see langword="null"/>, the seed of <c>[assembly: ConjectureSettings]</c> applies, or else
    /// a random one.
    /// </summary>
    public ulong? Seed { get; init; }

    /// <summary>
    /// Gets whether to try the constants in the code under test, such as the characters of a pattern. When <see langword="null"/>,
    /// <c>[assembly: ConjectureSettings]</c> decides, and the default is <see langword="true"/>.
    /// </summary>
    public bool? UseCodeConstants { get; init; }

    /// <summary>
    /// How long one call may take. The sizes go up in steps that keep a call below about 4 seconds, unless its time is exponential.
    /// </summary>
    internal TimeSpan CallTimeLimit { get; init; } = TimeSpan.FromSeconds(30);
}