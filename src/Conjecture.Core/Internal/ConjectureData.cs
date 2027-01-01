// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Conjecture.Internal;

internal sealed class ConjectureData
{
    // A record in a record in a record.
    private const int MaxPartDepth = 3;

    // One in this many values is close to an earlier one, and that one is among so many nodes before it.
    private const int EarlierRarity = 2;
    private const int EarlierNodes = 128;

    private readonly IRandom? rng;
    private readonly IReadOnlyList<IRNode>? replayNodes;
    private int cursor;
    private readonly List<IRNode> nodes;
    private readonly Dictionary<string, double> observations = [];
    private readonly bool isShrinking;
    private readonly List<CollectionSpan> collections = [];
    private readonly List<ValueSpan>? values;
    private readonly List<int>? ends;
    private readonly List<DrawnNumber> numbers = [];
    private bool frozen;
    private string? rejectionReason;
    private bool? hasCloseValues;
    private int repeatCursor;
    private int repeatEnd;
    private readonly CodeConstants? constants;
    private readonly bool notesArguments;
    private readonly Dictionary<string, ExampleLabel> labels = [];
    private readonly List<(string Name, ValueKind Kind)> argumentKinds = [];
    private readonly Lock knownBugsLock = new();
    private readonly HashSet<string> skippedBugs = [];
    private Dictionary<string, KnownBug>? knownBugs;
    private ExampleNote? note;
    private int notedNodes;
    private volatile bool isMakingArgument;
    private long argumentStarted;
    private readonly List<string> commands = [];

    internal Status Status { get; private set; } = Status.Valid;
    internal IReadOnlyList<IRNode> IRNodes => nodes;
    internal IReadOnlyDictionary<string, double> Observations => observations;

    /// <summary>The seed of the run that this example is from, or <see langword="null"/> if its values come from somewhere else.</summary>
    internal ulong? Seed { get; set; }

    /// <summary>Whether the test called <c>Property.ForAllSizes</c>, which takes seconds.</summary>
    internal bool MeasuresTime { get; set; }

    /// <summary>
    /// Whether a call could fail in <c>Property.ForAllFaults</c>, or <see langword="null"/> if the test didn't use it.
    /// </summary>
    internal bool? HadFaults { get; private set; }

    /// <summary>The largest size of a collection or string whose maximum was too high, or 0 if none was.</summary>
    internal int LimitedSize { get; private set; }

    /// <summary>How much longer than the deadline this example may block its thread, to tell a slow example from one that never ends.</summary>
    internal TimeSpan ExtraTime { get; set; }

    /// <summary>The time of the test that this example is from. A property inside the example ends with it.</summary>
    internal TimeBudget? Budget { get; set; }

    /// <summary>Whether a strategy makes an argument of the test right now. An example that missed its deadline can still do so.</summary>
    internal bool IsMakingArgument => isMakingArgument;

    /// <summary>How long the strategies took to make the arguments of the test. Leaves out a state machine, which runs the code under test.</summary>
    internal TimeSpan TimeForArguments { get; private set; }

    /// <summary>The commands of the state machine that is made right now. The last one may still run.</summary>
    internal IReadOnlyList<string> Commands
    {
        get
        {
            // An example that missed its deadline goes on, on its own thread.
            lock (commands)
            {
                return [.. commands];
            }
        }
    }

    /// <summary>The labels that the test asked about, and whether they apply to this example.</summary>
    internal IReadOnlyDictionary<string, ExampleLabel> Labels => labels;

    /// <summary>The known bugs that the test named, or <see langword="null"/> if it named none.</summary>
    internal IReadOnlyDictionary<string, KnownBug>? KnownBugs => knownBugs;

    /// <summary>The known bugs that failed a part of this example, which went on without that part.</summary>
    internal IReadOnlySet<string> SkippedBugs => skippedBugs;

    /// <summary>What kinds of arguments the test got. Empty when nobody needs to know.</summary>
    internal IReadOnlyList<(string Name, ValueKind Kind)> ArgumentKinds => argumentKinds;

    /// <summary>The collections among the nodes, in the order of their size nodes. Only known after a replay for the shrinker.</summary>
    internal IReadOnlyList<CollectionSpan> Collections => [.. collections.OrderBy(collection => collection.SizeNode)];

    /// <summary>The values that can contain others of the same kind. Only known after a replay for the shrinker.</summary>
    internal NestedValues Nested => values is null or []
        ? NestedValues.None
        : new([.. values.OrderBy(static value => value.Start).ThenByDescending(static value => value.End)], [.. ends!]);

    internal bool IsReplay => replayNodes is not null && Experiment is not { IsRedrawing: true };

    /// <summary>Where strategies choose edge cases with. <see langword="null"/> when the values are already decided.</summary>
    internal IRandom? EdgeCaseRandom => !IsReplay && repeatCursor >= repeatEnd ? rng : null;

    /// <summary>The source of all values. <see langword="null"/> in a replay.</summary>
    internal IRandom? Random => IsReplay ? null : rng;

    /// <summary>Whether the values are only made to show them, so that it is worth the time to note what they look like on the way.</summary>
    internal bool IsForMessage { get; private init; }

    /// <summary>Whether strings get their letters in the other case than the recorded one.</summary>
    internal bool SwapsCase { get; private init; }

    /// <summary>The change to try, when a failing example runs again to explain it.</summary>
    internal Experiment? Experiment { get; }

    private ConjectureData(IRandom rng, CodeConstants? constants = null, bool notesArguments = false)
    {
        this.notesArguments = notesArguments;
        this.constants = constants;
        this.rng = rng;
        this.nodes = [];
    }

    private ConjectureData(IReadOnlyList<IRNode> nodes, bool isShrinking = false)
    {
        this.isShrinking = isShrinking;
        values = isShrinking ? [] : null;
        ends = isShrinking ? [] : null;
        replayNodes = nodes;
        this.nodes = new(nodes.Count);
    }

    private ConjectureData(IReadOnlyList<IRNode> nodes, Experiment experiment, IRandom rng, CodeConstants? constants)
        : this(nodes)
    {
        this.constants = constants;
        Experiment = experiment;
        this.rng = rng;
    }

    internal static ConjectureData ForGeneration(IRandom rng, CodeConstants? constants = null, bool notesArguments = false)
    {
        return new(rng, constants, notesArguments);
    }

    internal static ConjectureData ForRecord(IReadOnlyList<IRNode> nodes)
    {
        return new(nodes);
    }

    /// <summary>A replay in which strings have their letters in the other case.</summary>
    internal static ConjectureData ForOtherCase(IReadOnlyList<IRNode> nodes)
    {
        return new(nodes) { SwapsCase = true };
    }

    /// <summary>A replay that makes the values for a failure message.</summary>
    internal static ConjectureData ForMessage(IReadOnlyList<IRNode> nodes)
    {
        return new(nodes) { IsForMessage = true };
    }

    /// <summary>
    /// A replay for the shrinker. A value that no longer fits is moved into the limits instead of ending the example,
    /// and <see cref="Collections"/> tells where the collections are.
    /// </summary>
    internal static ConjectureData ForShrinking(IReadOnlyList<IRNode> nodes)
    {
        return new(nodes, isShrinking: true);
    }

    /// <summary>A replay in which <paramref name="experiment"/> draws some arguments again, with <paramref name="rng"/>.</summary>
    internal static ConjectureData ForExperiment(IReadOnlyList<IRNode> nodes, Experiment experiment, IRandom rng, CodeConstants? constants = null)
    {
        return new(nodes, experiment, rng, constants);
    }

    /// <summary>
    /// Chooses a constant from the code under test for some of the values. A strategy asks for one before it asks for an edge case.
    /// </summary>
    /// <param name="strategy">The strategy that asks.</param>
    /// <param name="find">Finds the constants that the strategy can make.</param>
    /// <param name="chosen">The constant, if there is one.</param>
    internal bool TryChooseConstant<TStrategy, T>(
        TStrategy strategy, Func<TStrategy, CodeConstants, IEnumerable<Constant<T>>> find, [MaybeNullWhen(false)] out T chosen)
        where TStrategy : class
    {
        chosen = default;
        return constants is not null && EdgeCaseRandom is { } random && constants.TryChoose(random, strategy, find, out chosen);
    }

    /// <summary>Chooses a constant from the code under test every time, if there is one.</summary>
    /// <param name="strategy">What asks.</param>
    /// <param name="find">Finds the constants that the strategy can make.</param>
    /// <param name="chosen">The constant, if there is one.</param>
    internal bool TryChooseConstantAlways<TStrategy, T>(
        TStrategy strategy, Func<TStrategy, CodeConstants, IEnumerable<Constant<T>>> find, [MaybeNullWhen(false)] out T chosen)
        where TStrategy : class
    {
        chosen = default;
        return constants is not null && EdgeCaseRandom is { } random && constants.TryChooseAlways(random, strategy, find, out chosen);
    }

    /// <summary>
    /// For some of the values, chooses a node that was drawn before with the same limits, for a value that is close to that one.
    /// Returns its index.
    /// </summary>
    internal int? ChooseEarlier(IRNodeKind kind, ulong min, ulong max)
    {
        if (nodes.Count == 0 || EdgeCaseRandom is not { } random)
        {
            return null;
        }

        hasCloseValues ??= random.Below(2) == 0;
        if (!hasCloseValues.Value || random.Below(EarlierRarity) != 0)
        {
            return null;
        }

        // Start anywhere and take the first one that fits, going back and around.
        var count = Math.Min(nodes.Count, EarlierNodes);
        var skipped = random.Below(count);
        for (var i = 0; i < count; i++)
        {
            var index = nodes.Count - 1 - ((skipped + i) % count);
            var node = nodes[index];
            if (node.Kind == kind && node.Min == min && node.Max == max)
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>Notes that a collection or string gets at most <paramref name="size"/> items or characters, although it may have more.</summary>
    internal void NoteLimitedSize(int size)
    {
        LimitedSize = Math.Max(LimitedSize, size);
    }

    /// <summary>Notes what the last node stands for, so that a later value can be the end of a period.</summary>
    internal void NoteNumber(DrawnKind kind, long value)
    {
        if (!IsReplay && hasCloseValues != false)
        {
            numbers.Add(new(nodes.Count - 1, kind, value));
        }
    }

    /// <summary>
    /// Chooses the end of a period that starts with the number at <paramref name="node"/>. A number that was drawn right before
    /// or after it is the end itself, or how long the period is.
    /// </summary>
    internal long? ChooseEnd(int node, IRandom random)
    {
        var index = numbers.Count - 1;
        while (index >= 0 && numbers[index].Node > node)
        {
            index--;
        }

        // Most often, the start comes first and the rest right after it.
        var other = index + (random.Below(4) switch { < 2 => 1, 2 => 2, _ => -1 });
        return index >= 0 && numbers[index].Node == node && other >= 0 && other < numbers.Count
            ? EdgeCases.EndOf(random, numbers[index], numbers[other])
            : null;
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

    internal ulong NextFloat64(ulong min, ulong max, ulong? chosen = null)
    {
        return NextTyped(min, max, IRNodeKind.Float64, chosen);
    }

    internal ulong NextFloat32(ulong min, ulong max, ulong? chosen = null)
    {
        return NextTyped(min, max, IRNodeKind.Float32, chosen);
    }

    internal ulong NextStringLength(ulong min, ulong max, ulong? chosen = null)
    {
        return NextTyped(min, max, IRNodeKind.StringLength, chosen);
    }

    internal ulong NextStringChar(ulong min, ulong max, ulong? chosen = null)
    {
        return NextTyped(min, max, IRNodeKind.StringChar, chosen);
    }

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

    internal void EndCollection(int[]? starts, int count, ulong[]? firstValuesAlone = null)
    {
        if (starts is not null)
        {
            collections.Add(new(starts[0] - 1, starts[..(count + 1)], firstValuesAlone));
        }
    }

    /// <summary>Starts noting where a value is that can contain others of the same kind.</summary>
    internal ValueStart StartValue()
    {
        return new(nodes.Count, ends?.Count ?? 0);
    }

    /// <summary>Notes where the value ends that began at <paramref name="start"/>.</summary>
    /// <param name="start">What <see cref="StartValue"/> returned.</param>
    /// <param name="kind">What made the value: a type of strategy, or the code that a strategy calls.</param>
    /// <param name="levels">How many levels the value can have, if the node before it says so.</param>
    internal void EndValue(ValueStart start, object kind, int? levels = null)
    {
        values?.Add(new(kind is Delegate code ? code.Method : kind, start.Node, nodes.Count, start.End, ends!.Count, levels));
    }

    /// <summary>Notes that a strategy is as deep as it goes. Further out, it would now choose whether to go deeper.</summary>
    internal void NoteEnd()
    {
        ends?.Add(nodes.Count);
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

        return Experiment?.Choose(min, max) ?? chosen ?? (PrngAdapter.NextUInt64(rng!, max - min) + min);
    }

    internal void InsertCommandStart()
    {
        ThrowIfNotActive();
        if (IsReplay)
        {
            nodes.Add(ConsumeCommandStart());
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

    /// <summary>Notes that the example used <c>Property.ForAllFaults</c>. When it did more than once, one call that could fail is enough.</summary>
    internal void AddFaultTest(bool hadCalls)
    {
        lock (labels)
        {
            HadFaults = hadCalls || HadFaults is true;
        }
    }

    /// <summary>Notes whether <paramref name="label"/> applies. When a test asks more than once, one <see langword="true"/> is enough.</summary>
    internal void AddLabel(string label, bool applies, double atLeast, double atMost)
    {
        // Unlike an observation, a label can come from code that runs in parallel.
        lock (labels)
        {
            if (frozen)
            {
                throw new InvalidOperationException("Cannot add a label to an example that has ended.");
            }

            labels[label] = labels.TryGetValue(label, out var known)
                ? new(known.Applies || applies, Math.Max(known.AtLeast, atLeast), Math.Min(known.AtMost, atMost))
                : new(applies, atLeast, atMost);
        }
    }

    /// <summary>Notes whether each failure of this example is a known bug. When a test says so more than once, one <see langword="true"/> is enough.</summary>
    internal void AddKnownBug(string description, bool applies)
    {
        lock (knownBugsLock)
        {
            GetKnownBug(description).Applies |= applies;
        }
    }

    /// <summary>Notes how to tell whether a failure of this example is a known bug.</summary>
    internal void AddKnownBug(string description, Func<Exception, bool> isBug)
    {
        lock (knownBugsLock)
        {
            GetKnownBug(description).Add(isBug);
        }
    }

    /// <summary>Returns the description of the known bug that <paramref name="failure"/> comes from, or <see langword="null"/>.</summary>
    internal string? FindKnownBug(Exception failure)
    {
        if (knownBugs is null || failure is ConjectureException or TestStoppedException or UnsatisfiedAssumptionException)
        {
            return null;
        }

        // The test knows what its code throws, and not how ForAllEqual reports it.
        failure = AnswersDifferException.FindThrown(failure) ?? failure;
        var inner = failure is PropertyFailedException ? failure.InnerException : null;
        lock (knownBugsLock)
        {
            foreach ((var description, var bug) in knownBugs)
            {
                if (bug.Explains(failure) || (inner is not null && bug.Explains(inner)))
                {
                    return description;
                }
            }
        }

        return null;
    }

    /// <summary>Returns whether <paramref name="failure"/> of a part of this example is a known bug, and remembers which.</summary>
    internal bool SkipKnownBug(Exception failure)
    {
        if (FindKnownBug(failure) is not { } description)
        {
            return false;
        }

        lock (knownBugsLock)
        {
            skippedBugs.Add(description);
        }

        return true;
    }

    private KnownBug GetKnownBug(string description)
    {
        if (frozen)
        {
            throw new InvalidOperationException("Cannot add a known bug to an example that has ended.");
        }

        knownBugs ??= [];
        if (!knownBugs.TryGetValue(description, out var bug))
        {
            bug = new();
            knownBugs.Add(description, bug);
        }

        return bug;
    }

    /// <summary>Tells an experiment that the next draws are for one argument of the test, up to <see cref="EndArgument"/>.</summary>
    internal void StartArgument()
    {
        isMakingArgument = true;
        argumentStarted = Stopwatch.GetTimestamp();
        Experiment?.StartArgument(nodes.Count);
    }

    internal void EndArgument(string name, object? value, TupleNames? names = null)
    {
        isMakingArgument = false;
        lock (commands)
        {
            TimeForArguments += commands.Count == 0 ? Stopwatch.GetElapsedTime(argumentStarted) : TimeSpan.Zero;
            commands.Clear();
        }

        if (notesArguments)
        {
            // Right away, because the test may change a collection.
            NoteKinds(new(name, value, names), 0);
        }

        cursor = Experiment?.EndArgument(value, names, nodes.Count) ?? cursor;
    }

    /// <summary>Notes the kind of a value, and of the parts of one that is no kind itself, such as <c>order.Total</c>.</summary>
    private void NoteKinds(ValuePart whole, int depth)
    {
        if (whole.Value is byte[] file && DamageNotes.KindsOf(file) is { } damage)
        {
            // The size of the file says little about what was tested.
            argumentKinds.AddRange(damage.Select(kind => (whole.Name, kind)));
            return;
        }

        var kind = ValueKind.Of(whole.Value);
        argumentKinds.Add((whole.Name, kind));
        if (kind == ValueKind.Other && depth < MaxPartDepth)
        {
            foreach (var part in ValueParts.Of(whole.Value))
            {
                var renamed = part.Rename(whole.Names);
                NoteKinds(renamed with { Name = $"{whole.Name}.{renamed.Name}" }, depth + 1);
            }
        }
    }

    /// <summary>Makes a value that <see cref="DrawPart"/> draws the parts of. An experiment can then change one of them.</summary>
    internal T DrawObject<T>(Func<T> make)
    {
        return Experiment is { } experiment ? experiment.DrawObject(this, make) : make();
    }

    internal T DrawPart<T>(Strategy<T> strategy)
    {
        return Experiment is { } experiment ? experiment.DrawPart(this, strategy.Generate) : strategy.Generate(this);
    }

    /// <summary>Goes on with the recorded node at <paramref name="node"/>.</summary>
    internal void MoveTo(int node)
    {
        cursor = node;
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
        notedNodes = Math.Min(notedNodes, length);
        repeatEnd = Math.Min(repeatEnd, length);
        collections.RemoveAll(collection => collection.SizeNode >= length);
        numbers.RemoveAll(number => number.Node >= length);
        values?.RemoveAll(value => value.End > length);
        ends?.RemoveAll(end => end > length);
    }

    /// <summary>Replaces the number at <paramref name="node"/> with the one that was used, such as when a collection got fewer elements than planned.</summary>
    internal void ReplaceInteger(int node, ulong value)
    {
        nodes[node] = nodes[node].WithValue(value);
        notedNodes = Math.Min(notedNodes, node);
    }

    internal void MarkInvalid()
    {
        Status = Status.Invalid;
    }

    /// <summary>Ends the example, because a strategy found no value. <paramref name="reason"/> says why.</summary>
    /// <returns>The exception to throw. If code of the user catches it, the next draw throws it again.</returns>
    internal UnsatisfiedAssumptionException Reject(string reason)
    {
        MarkInvalid();
        rejectionReason = reason;
        return new(reason);
    }

    /// <summary>Throws if a strategy found no value for this example, also when code of the user caught that exception.</summary>
    internal void ThrowIfRejected()
    {
        if (Status == Status.Invalid)
        {
            throw rejectionReason is null ? new UnsatisfiedAssumptionException() : new UnsatisfiedAssumptionException(rejectionReason);
        }
    }

    internal void MarkInteresting()
    {
        Status = Status.Interesting;
    }

    internal void Freeze()
    {
        frozen = true;
        note?.End();
        note = null;
    }

    /// <summary>Keeps the input of this example in <paramref name="newNote"/> while it runs, in case that it ends the process.</summary>
    internal void StartNote(ExampleNote newNote, ReadOnlySpan<byte> test)
    {
        note = newNote;
        notedNodes = 0;
        newNote.Start(test, Seed);
    }

    /// <summary>Notes all values, right before the test runs with them.</summary>
    internal void NoteInput()
    {
        note?.ClearCommands();
        NoteNodes();
    }

    /// <summary>Notes the command that runs next, and the values so far.</summary>
    internal void NoteCommand(string command)
    {
        lock (commands)
        {
            commands.Add(command);
        }

        note?.AddCommand(command);
        NoteNodes();
    }

    private void NoteNodes()
    {
        note?.Write(CollectionsMarshal.AsSpan(nodes), notedNodes);
        notedNodes = nodes.Count;
    }

    private IRNode ConsumeReplayNode()
    {
        if (cursor >= replayNodes!.Count)
        {
            Status = Status.Overrun;
            throw new InvalidOperationException("Replay IR exhausted.");
        }

        // When a command needs more values than were recorded for it, the next command keeps its own.
        return isShrinking && replayNodes[cursor].Kind == IRNodeKind.CommandStart ? replayNodes[cursor] : replayNodes[cursor++];
    }

    private IRNode ConsumeCommandStart()
    {
        // When a command needs fewer values than were recorded for it, the next command doesn't get the rest.
        while (isShrinking && cursor < replayNodes!.Count && replayNodes[cursor].Kind != IRNodeKind.CommandStart)
        {
            cursor++;
        }

        var node = ConsumeReplayNode();
        cursor += isShrinking ? 1 : 0;
        return node;
    }

    private void ThrowIfNotActive()
    {
        if (!frozen)
        {
            ThrowIfRejected();
        }

        if (frozen || Status != Status.Valid)
        {
            throw new InvalidOperationException("Cannot generate from a frozen or non-valid ConjectureData.");
        }
    }
}