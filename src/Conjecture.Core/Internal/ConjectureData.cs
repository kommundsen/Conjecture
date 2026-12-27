// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Buffers;
using System.Reflection;

namespace Conjecture.Internal;

internal sealed class ConjectureData
{
    private readonly IRandom? rng;
    private readonly IReadOnlyList<IRNode>? replayNodes;
    private int cursor;
    private readonly List<IRNode> nodes;
    private readonly Dictionary<string, double> observations = [];
    private readonly bool choosesEdgeCases;
    private readonly bool isShrinking;
    private readonly List<CollectionSpan> collections = [];
    private bool frozen;
    private int repeatCursor;
    private int repeatEnd;
    private readonly Experiment? experiment;
    private readonly bool notesArguments;
    private readonly List<LabelledExample> labels = [];
    private readonly bool usesConstants;
    private bool isRedrawing;
    private int argumentStart;
    private Int128? forcedNumber;
    private (object Value, Int128 Position, int Start, int End)? lastNumber;

    internal Status Status { get; private set; } = Status.Valid;
    internal IReadOnlyList<IRNode> IRNodes => nodes;
    internal IReadOnlyDictionary<string, double> Observations => observations;

    /// <summary>The collections among the nodes, in the order of their size nodes. Only known after a replay for the shrinker.</summary>
    internal IReadOnlyList<CollectionSpan> Collections => [.. collections.OrderBy(collection => collection.SizeNode)];

    internal bool IsReplay => replayNodes is not null && !isRedrawing;

    /// <summary>Where strategies choose edge cases with. <see langword="null"/> when the values are already decided.</summary>
    internal IRandom? EdgeCaseRandom => choosesEdgeCases && !IsReplay && repeatCursor >= repeatEnd ? rng : null;

    /// <summary>The source of all values. <see langword="null"/> in a replay.</summary>
    internal IRandom? Random => IsReplay ? null : rng;

    /// <summary>What the code under test compares with. <see langword="null"/> when it isn't used.</summary>
    internal CodeConstants? Constants { get; private set; }

    private ConjectureData(IRandom rng, bool usesConstants = false, bool notesArguments = false)
    {
        this.notesArguments = notesArguments;
        this.usesConstants = usesConstants;
        choosesEdgeCases = rng is not BufferRandom;
        this.rng = rng;
        this.nodes = [];
    }

    private ConjectureData(IReadOnlyList<IRNode> nodes, bool isShrinking = false)
    {
        this.isShrinking = isShrinking;
        replayNodes = nodes;
        this.nodes = new(nodes.Count);
    }

    private ConjectureData(Experiment experiment, bool usesConstants)
        : this(experiment.Nodes)
    {
        this.experiment = experiment;
        this.usesConstants = usesConstants;
        rng = experiment.Random;
        choosesEdgeCases = true;
    }

    internal static ConjectureData ForGeneration(IRandom rng, bool usesConstants = false, bool notesArguments = false) => new(rng, usesConstants, notesArguments);

    /// <summary>A replay that draws some arguments again, and notes what became of each one in <see cref="Arguments"/>.</summary>
    internal static ConjectureData ForExperiment(Experiment experiment, bool usesConstants) => new(experiment, usesConstants);
    internal static ConjectureData ForRecord(IReadOnlyList<IRNode> nodes) => new(nodes);

    /// <summary>
    /// A replay for the shrinker. A value that no longer fits is moved into the limits instead of ending the example,
    /// and <see cref="Collections"/> tells where the collections are.
    /// </summary>
    internal static ConjectureData ForShrinking(IReadOnlyList<IRNode> nodes) => new(nodes, isShrinking: true);

    internal static ConjectureData FromBuffer(byte[] buffer) => new(new BufferRandom(buffer));

    /// <summary>The arguments of the test. Only known in an experiment.</summary>
    internal List<DrawnArgument> Arguments { get; } = [];

    internal void UseConstantsOf(MethodBase test)
    {
        if (usesConstants && (experiment is not null || !IsReplay))
        {
            Constants ??= CodeConstants.For(test);
        }
    }

    internal void StartArgument()
    {
        if (experiment is null)
        {
            return;
        }

        argumentStart = nodes.Count;
        lastNumber = null;
        isRedrawing = experiment.Redrawn.Contains(Arguments.Count);
        forcedNumber = isRedrawing ? experiment.Number : null;
    }

    internal void EndArgument(object? value)
    {
        if (experiment is null)
        {
            if (notesArguments)
            {
                Arguments.Add(new(0, 0, value, null));
            }

            return;
        }

        // The number that was drawn is only the argument when nothing changed it on the way.
        var number = lastNumber is { } last && last.Start == argumentStart && last.End == nodes.Count && last.Value.Equals(value)
            ? last.Position
            : (Int128?)null;
        if (isRedrawing)
        {
            cursor = experiment.Arguments[Arguments.Count].End;
            isRedrawing = false;
        }

        Arguments.Add(new(argumentStart, nodes.Count, value, number));
    }

    /// <summary>The position on the number line that an experiment wants instead of a drawn number.</summary>
    internal Int128? TakeForcedNumber()
    {
        if (!isRedrawing || experiment!.Number is null)
        {
            return null;
        }

        var number = forcedNumber ?? throw new UnsatisfiedAssumptionException();
        forcedNumber = null;
        return number;
    }

    /// <summary>Notes a number and its position among the other values of its type, for an experiment.</summary>
    internal T NoteNumber<T>(T value, Int128? position, int start)
        where T : notnull
    {
        if (experiment is not null)
        {
            lastNumber = position is { } known ? (value, known, start, nodes.Count) : null;
        }

        return value;
    }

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
        if (IsReplay)
        {
            var node = MoveIntoLimits(ConsumeReplayNode(), IRNodeKind.Integer, min, max);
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
        if (IsReplay)
        {
            var node = MoveIntoLimits(ConsumeReplayNode(), IRNodeKind.Boolean, 0UL, 1UL);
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
        if (IsReplay)
        {
            var node = MoveIntoLimits(ConsumeReplayNode(), kind, min, max);
            if (node.Kind != kind || node.Value < min || node.Value > max)
            {
                Status = Status.Overrun;
                throw new InvalidOperationException($"Replay node misaligned with requested {kind} range.");
            }
            nodes.Add(node);
            return node.Value;
        }
        var value = DrawValue(min, max, kind, chosen);
        nodes.Add(IRNode.For(kind, value, min, max));
        return value;
    }

    private IRNode MoveIntoLimits(IRNode node, IRNodeKind kind, ulong min, ulong max)
    {
        return isShrinking ? IRNode.For(kind, node.Kind == kind ? Math.Clamp(node.Value, min, max) : min, min, max) : node;
    }

    /// <summary>
    /// Starts noting where the elements of a collection are, right after its size was drawn.
    /// Returns <see langword="null"/> when nobody needs to know.
    /// </summary>
    internal int[]? StartCollection(int count)
    {
        if (!isShrinking)
        {
            return null;
        }

        var starts = new int[count + 1];
        starts[0] = nodes.Count;
        return starts;
    }

    internal void EndElement(int[]? starts, int index)
    {
        starts?[index + 1] = nodes.Count;
    }

    internal void EndCollection(int[]? starts, int count)
    {
        if (starts is not null)
        {
            collections.Add(new(starts[0] - 1, starts[..(count + 1)]));
        }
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
        if (IsReplay)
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
        if (IsReplay)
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

    /// <summary>What the test said about this example.</summary>
    internal IReadOnlyList<LabelledExample> Labels => labels;

    internal void AddLabel(string label, bool applies, double atLeast)
    {
        labels.Add(new(label, applies, atLeast));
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
        collections.RemoveAll(collection => collection.SizeNode >= length);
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