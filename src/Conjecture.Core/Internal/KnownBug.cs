// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>What one example said about a bug that <c>Property.KnownBug</c> named.</summary>
internal sealed class KnownBug
{
    private readonly List<Func<Exception, bool>> checks = [];

    /// <summary>Whether every failure of the example is this bug.</summary>
    internal bool Applies { get; set; }

    /// <summary>Whether the example could fail because of it.</summary>
    internal bool IsPossible => Applies || checks.Count > 0;

    internal void Add(Func<Exception, bool> isBug)
    {
        checks.Add(isBug);
    }

    internal bool Explains(Exception failure)
    {
        return Applies || checks.Exists(isBug => isBug(failure));
    }
}