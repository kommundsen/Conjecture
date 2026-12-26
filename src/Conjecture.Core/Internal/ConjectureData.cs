// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Buffers;

namespace Conjecture.Internal;

internal sealed class ConjectureData
{
    private readonly IRandom? rng;
    private readonly IReadOnlyList<IRNode>? replayNodes;
    private int cursor;
    private readonly List<IRNode> nodes;
    private readonly Dictionary<string, double> observations = [];
    private readonly bool choosesEdgeCases;
    private bool frozen;
    private int repeatCursor;
    private int repeatEnd;

    internal Status Status { get; private set; } = Status.Valid;
    internal IReadOnlyList<IRNode> IRNodes => nodes;
    internal IReadOnlyDictionary<string, double> Observations => observations;
    internal bool IsReplay => replayNodes is not null;

    /// <summary>Where strategies choose edge cases with. <see langword="null"/> when the values are already decided.</summary>
    internal IRandom? EdgeCaseRandom => choosesEdgeCases && repeatCursor >= repeatEnd ? rng : null;

    /// <summary>The source of all values. <see langword="null"/> in a replay.</summary>
    internal IRandom? Random => rng;

    private ConjectureData(IRandom rng)
    {
        choosesEdgeCases = rng is not BufferRandom;
        this.rng = rng;
        this.nodes = [];
    }

    private ConjectureData(IReadOnlyList<IRNode> nodes)
    {
        replayNodes = nodes;
        this.nodes = new(nodes.Count);
    }

    internal static ConjectureData ForGeneration(IRandom rng) => new(rng);
    internal static ConjectureData ForRecord(IReadOnlyList<IRNode> nodes) => new(nodes);
    internal static ConjectureData FromBuffer(byte[] buffer) => new(new BufferRandom(buffer));

    /// <summary>
    /// Makes the next draws repeat the values that were drawn from <paramref name="start"/> up to <paramref name="end"/>.
    /// It stops at the first draw that they don't fit.
    /// </summary>
    internal void RepeatNodes(int start, int end)
    {
        repeatCursor = start;
        repeatEnd = end;
    }

    /// <summary>Draws a number. A new example uses <paramref name="chosen"/> if a strategy chose one, and a random number otherwise.</summary>
    internal ulong NextInteger(ulong min, ulong max, ulong? chosen = null)
    {
        ThrowIfNotActive();
        if (replayNodes is not null)
        {
            var node = ConsumeReplayNode();
            if (node.Kind != IRNodeKind.Integer || node.Value < min || node.Value > max)
            {
                Status = Status.Overrun;
                throw new InvalidOperationException("Replay node misaligned with requested Integer range.");
            }
            nodes.Add(node);
            return node.Value;
        }
        var value = DrawValue(min, max, IRNodeKind.Integer, chosen);
        nodes.Add(IRNode.ForInteger(value, min, max));
        return value;
    }

    internal bool NextBoolean()
    {
        ThrowIfNotActive();
        if (replayNodes is not null)
        {
            var node = ConsumeReplayNode();
            if (node.Kind != IRNodeKind.Boolean)
            {
                Status = Status.Overrun;
                throw new InvalidOperationException("Replay node misaligned with requested Boolean generation.");
            }
            nodes.Add(node);
            return node.Value == 1UL;
        }
        var value = DrawValue(0UL, 1UL, IRNodeKind.Boolean, null) == 1UL;
        nodes.Add(IRNode.ForBoolean(value));
        return value;
    }

    internal ulong NextFloat64(ulong min, ulong max, ulong? chosen = null) => NextTyped(min, max, IRNodeKind.Float64, chosen);
    internal ulong NextFloat32(ulong min, ulong max, ulong? chosen = null) => NextTyped(min, max, IRNodeKind.Float32, chosen);
    internal ulong NextStringLength(ulong min, ulong max, ulong? chosen = null) => NextTyped(min, max, IRNodeKind.StringLength, chosen);
    internal ulong NextStringChar(ulong min, ulong max, ulong? chosen = null) => NextTyped(min, max, IRNodeKind.StringChar, chosen);

    private ulong NextTyped(ulong min, ulong max, IRNodeKind kind, ulong? chosen)
    {
        ThrowIfNotActive();
        if (replayNodes is not null)
        {
            var node = ConsumeReplayNode();
            if (node.Kind != kind || node.Value < min || node.Value > max)
            {
                Status = Status.Overrun;
                throw new InvalidOperationException($"Replay node misaligned with requested {kind} range.");
            }
            nodes.Add(node);
            return node.Value;
        }
        var value = DrawValue(min, max, kind, chosen);
        nodes.Add(kind switch
        {
            IRNodeKind.Float64 => IRNode.ForFloat64(value, min, max),
            IRNodeKind.Float32 => IRNode.ForFloat32(value, min, max),
            IRNodeKind.StringLength => IRNode.ForStringLength(value, min, max),
            IRNodeKind.StringChar => IRNode.ForStringChar(value, min, max),
            _ => IRNode.ForInteger(value, min, max),
        });
        return value;
    }

    private ulong DrawValue(ulong min, ulong max, IRNodeKind kind, ulong? chosen)
    {
        if (repeatCursor < repeatEnd)
        {
            var repeated = nodes[repeatCursor++];
            if (repeated.Kind == kind && repeated.Value >= min && repeated.Value <= max)
            {
                return repeated.Value;
            }

            repeatEnd = 0;
        }

        return chosen ?? (PrngAdapter.NextUInt64(rng!, max - min) + min);
    }

    internal byte[] NextBytes(int length)
    {
        ThrowIfNotActive();
        if (replayNodes is not null)
        {
            var node = ConsumeReplayNode();
            if (node.Kind != IRNodeKind.Bytes || (int)node.Value != length)
            {
                Status = Status.Overrun;
                throw new InvalidOperationException("Replay node misaligned with requested Bytes generation.");
            }
            nodes.Add(node);
            return node.RawBytes ?? new byte[(int)node.Value];
        }
        var rented = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            rng!.NextBytes(rented.AsSpan(0, length));
            var result = rented[..length];
            nodes.Add(IRNode.ForBytes(length, result));
            return result;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    internal void InsertCommandStart()
    {
        ThrowIfNotActive();
        if (replayNodes is not null)
        {
            nodes.Add(ConsumeReplayNode());
        }
        else
        {
            nodes.Add(IRNode.ForCommandStart());
        }
    }

    internal void RecordObservation(string label, double value)
    {
        if (frozen)
        {
            throw new InvalidOperationException("Cannot record observations on frozen ConjectureData.");
        }

        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new ArgumentException("Observation value must be finite.", nameof(value));
        }

        observations[label] = value;
    }

    internal int NodeCount => nodes.Count;

    internal void TruncateNodes(int length)
    {
        if (length < 0 || length > nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length,
                $"Cannot truncate to {length}; current node count is {nodes.Count}.");
        }
        nodes.RemoveRange(length, nodes.Count - length);
        repeatEnd = Math.Min(repeatEnd, length);
    }

    internal void MarkInvalid() => Status = Status.Invalid;
    internal void MarkInteresting() => Status = Status.Interesting;
    internal void Freeze() => frozen = true;

    private IRNode ConsumeReplayNode()
    {
        if (cursor >= replayNodes!.Count)
        {
            Status = Status.Overrun;
            throw new InvalidOperationException("Replay IR exhausted.");
        }
        return replayNodes[cursor++];
    }

    private void ThrowIfNotActive()
    {
        if (frozen || Status != Status.Valid)
        {
            throw new InvalidOperationException("Cannot generate from a frozen or non-valid ConjectureData.");
        }
    }
}