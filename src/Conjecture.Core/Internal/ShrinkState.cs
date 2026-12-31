// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

internal sealed class ShrinkState
{
    private readonly long started = Stopwatch.GetTimestamp();
    private readonly TimeSpan? timeLimit;
    private readonly Func<IReadOnlyList<IRNode>, ValueTask<ShrinkAttempt>> attempt;

    // The passes often come up with the same candidate again. A hash is enough to tell, since 128 bits don't collide by chance.
    private readonly HashSet<UInt128> tried = [];

    private readonly HashSet<(string Pass, UInt128 Candidate)> measured = [];

    internal IReadOnlyList<IRNode> Nodes { get; private set; }

    /// <summary>The collections among <see cref="Nodes"/>, in the order of their size nodes.</summary>
    internal IReadOnlyList<CollectionSpan> Collections { get; private set; } = [];

    /// <summary>The values among <see cref="Nodes"/> that can contain others of the same kind.</summary>
    internal NestedValues Nested { get; private set; } = NestedValues.None;

    internal ShrinkState(IReadOnlyList<IRNode> nodes, Func<IReadOnlyList<IRNode>, ValueTask<Status>> isInteresting, TimeSpan? timeLimit = null)
        : this(nodes, async candidate => new ShrinkAttempt(await isInteresting(candidate), candidate, []), timeLimit)
    {
    }

    internal ShrinkState(IReadOnlyList<IRNode> nodes, Func<IReadOnlyList<IRNode>, ValueTask<ShrinkAttempt>> attempt, TimeSpan? timeLimit = null)
    {
        Nodes = nodes;
        this.timeLimit = timeLimit;
        this.attempt = attempt;
        tried.Add(ShrinkHelper.Hash(nodes));
    }

    internal int ShrinkCount { get; private set; }

    /// <summary>The first bug in Conjecture that a pass ran into. The smallest example so far is still good.</summary>
    internal Exception? Error { get; set; }

    /// <summary>Runs the example that it starts from, to learn where its collections and nested values are.</summary>
    /// <exception cref="ShrinkTimeLimitException">Thrown when the time for shrinking is up.</exception>
    internal async ValueTask FindCollections()
    {
        if (Nodes.Count == 0)
        {
            return;
        }

        if (Stopwatch.GetElapsedTime(started) >= timeLimit)
        {
            throw new ShrinkTimeLimitException();
        }

        var first = await attempt(Nodes);
        if (first.Status == Status.Interesting)
        {
            Use(first);
        }
    }

    /// <summary>
    /// Replaces the nodes with <paramref name="candidate"/> if it is still interesting. Returns <see langword="false"/>
    /// if it isn't, or if it was tried before.
    /// </summary>
    /// <exception cref="ShrinkTimeLimitException">Thrown when the time for shrinking is up.</exception>
    internal async ValueTask<bool> TryUpdate(IReadOnlyList<IRNode> candidate)
    {
        if (Stopwatch.GetElapsedTime(started) >= timeLimit)
        {
            throw new ShrinkTimeLimitException();
        }

        if (!tried.Add(ShrinkHelper.Hash(candidate)))
        {
            return false;
        }

        var result = await attempt(candidate);
        if (result.Status != Status.Interesting)
        {
            return false;
        }

        Use(result);
        ShrinkCount++;
        return true;
    }

    /// <summary>
    /// The nodes that a run with <paramref name="candidate"/> uses, which can be fewer. Returns <see langword="null"/> if the same pass
    /// measured it before, or if it is still interesting. Then it replaces <see cref="Nodes"/>, as in <see cref="TryUpdate"/>.
    /// </summary>
    /// <param name="candidate">What to run.</param>
    /// <param name="pass">The name of the pass that asks.</param>
    /// <exception cref="ShrinkTimeLimitException">Thrown when the time for shrinking is up.</exception>
    internal async ValueTask<IReadOnlyList<IRNode>?> FindUsedNodes(IReadOnlyList<IRNode> candidate, string pass)
    {
        if (Stopwatch.GetElapsedTime(started) >= timeLimit)
        {
            throw new ShrinkTimeLimitException();
        }

        if (!measured.Add((pass, ShrinkHelper.Hash(candidate))))
        {
            return null;
        }

        var result = await attempt(candidate);
        if (result.Status != Status.Interesting)
        {
            return result.Nodes;
        }

        Use(result);
        ShrinkCount++;
        return null;
    }

    private void Use(ShrinkAttempt result)
    {
        Nodes = result.Nodes;
        Collections = result.Collections;
        Nested = result.Nested ?? NestedValues.None;
        tried.Add(ShrinkHelper.Hash(Nodes));
    }
}