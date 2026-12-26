// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

internal sealed class ShrinkState
{
    private readonly long started = Stopwatch.GetTimestamp();
    private readonly TimeSpan? timeLimit;
    private readonly Func<IReadOnlyList<IRNode>, ValueTask<Status>> isInteresting;

    internal IReadOnlyList<IRNode> Nodes { get; private set; }

    internal ShrinkState(IReadOnlyList<IRNode> nodes, Func<IReadOnlyList<IRNode>, ValueTask<Status>> isInteresting, TimeSpan? timeLimit = null)
    {
        Nodes = nodes;
        this.timeLimit = timeLimit;
        this.isInteresting = isInteresting;
    }

    internal int ShrinkCount { get; private set; }

    /// <summary>Index of the node most recently modified by a successful TryUpdate call, or -1.</summary>
    internal int LastModifiedIndex { get; private set; } = -1;

    /// <summary>
    /// Try replacing current nodes with <paramref name="candidate"/>.
    /// Updates state and returns true only if the candidate is still interesting.
    /// Resets <see cref="LastModifiedIndex"/> to -1 on success.
    /// </summary>
    internal async ValueTask<bool> TryUpdate(IReadOnlyList<IRNode> candidate)
    {
        return await TryUpdate(candidate, -1);
    }

    /// <summary>
    /// Try replacing current nodes with <paramref name="candidate"/>, recording
    /// <paramref name="modifiedIndex"/> as <see cref="LastModifiedIndex"/> on success.
    /// </summary>
    /// <exception cref="ShrinkTimeLimitException">Thrown when the time for shrinking is up.</exception>
    internal async ValueTask<bool> TryUpdate(IReadOnlyList<IRNode> candidate, int modifiedIndex)
    {
        if (Stopwatch.GetElapsedTime(started) >= timeLimit)
        {
            throw new ShrinkTimeLimitException();
        }

        if (await isInteresting(candidate) == Status.Interesting)
        {
            Nodes = candidate;
            ShrinkCount++;
            LastModifiedIndex = modifiedIndex;
            return true;
        }
        return false;
    }
}