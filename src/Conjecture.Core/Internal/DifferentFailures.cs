// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Collects one example for each different failure of a run. <see cref="FailureOrigin"/> tells them apart.</summary>
/// <param name="rerun">Runs an example again, and returns what it throws or <see langword="null"/>.</param>
internal sealed class DifferentFailures(Func<IReadOnlyList<IRNode>, Task<Exception?>> rerun)
{
    /// <summary>More of them would be hard to read, and one mistake can cause many.</summary>
    internal const int Most = 5;

    private readonly List<FoundFailure> found = [];
    private readonly List<List<FailureOrigin>> origins = [];

    internal int Count => found.Count;

    internal bool IsFull => found.Count >= Most;

    internal FoundFailure this[int index] => found[index];

    /// <summary>Adds a failure, unless an earlier one is the same or there are enough.</summary>
    internal async Task Add(FoundFailure failure)
    {
        // An error of Conjecture itself says something about the test and not about the code under test.
        if (IsFull || (failure.Failure is ConjectureException && found.Count > 0))
        {
            return;
        }

        var origin = FailureOrigin.Of(failure.Failure);
        if (origins.Any(known => known.Any(origin.IsSameAs)))
        {
            return;
        }

        // The runtime optimizes code while it runs, which can move the place that a stack trace shows.
        // So see where the earlier ones fail now.
        for (var i = 0; i < found.Count; i++)
        {
            if (found[i].Failure.GetType() == failure.Failure.GetType() && await rerun(found[i].Nodes) is { } again)
            {
                origins[i].Add(FailureOrigin.Of(again));
                if (origins[i].Any(origin.IsSameAs))
                {
                    return;
                }
            }
        }

        found.Add(failure);
        origins.Add([origin]);
    }
}