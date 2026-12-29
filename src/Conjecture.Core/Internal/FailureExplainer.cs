// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Numerics;

namespace Conjecture.Internal;

/// <summary>What a change to a failing example did.</summary>
internal enum Effect
{
    SameFailure,
    OtherFailure,
    Passes,

    /// <summary>The example was rejected or took too long.</summary>
    Unknown,
}

/// <summary>Remarks about the arguments of a failing example and the parts of them, by index of the argument, and one about all of them.</summary>
internal sealed record Explanation(IReadOnlyDictionary<int, string> Remarks, string? Summary);

/// <summary>
/// Changes one argument of the smallest failing example at a time, to see which other values fail as well. When that says nothing
/// about a record or tuple, it changes one part of it at a time.
/// Each remark is about one argument or part, with the others as they are in the example.
/// </summary>
internal sealed class FailureExplainer
{
    // When this many random values all fail, fewer than 1 in 11 values pass, with 99% certainty. Hypothesis uses the same number.
    private const int EnoughFailures = 50;
    private const int EnoughForLimits = 25;
    private const int MaxAttempts = 100;

    // How many numbers to try next to one that the strategy doesn't make.
    private const int MaxNeighbors = 4;

    private const int MaxParts = 30;
    private const string EveryValueFails = "every value tried fails";

    private static readonly Dictionary<string, int> NoChange = [];

    private readonly IReadOnlyList<IRNode> nodes;
    private readonly Func<ConjectureData, TimeSpan, ValueTask<Effect>> run;
    private readonly TimeSpan timeLimit;
    private readonly CodeConstants? constants;
    private readonly long started = Stopwatch.GetTimestamp();
    private readonly SplittableRandom random;
    private readonly Dictionary<int, string> remarks = [];
    private readonly Dictionary<string, int> free = [];
    private int partCount;

    private IReadOnlyList<DrawnArgument> arguments = [];

    private FailureExplainer(IReadOnlyList<IRNode> nodes, Func<ConjectureData, TimeSpan, ValueTask<Effect>> run, TimeSpan timeLimit, CodeConstants? constants)
    {
        this.constants = constants;
        this.nodes = nodes;
        this.run = run;
        this.timeLimit = timeLimit;

        // The same example always gets the same remarks.
        random = new((ulong)ShrinkHelper.Hash(nodes));
    }

    private readonly record struct Variation(Effect Effect, DrawnArgument Argument)
    {
        internal bool IsKnown => Effect != Effect.Unknown;

        internal bool Fails => Effect == Effect.SameFailure;

        internal BigInteger? Position => Argument.Number?.Value;
    }

    /// <summary>What to change.</summary>
    /// <param name="Original">The argument or part in the failing example.</param>
    /// <param name="Siblings">The other arguments, or the other parts of the same value.</param>
    /// <param name="Owner">The path of the value that has the part as a member.</param>
    /// <param name="Names">What a part can be called, because these members had its value every time so far.</param>
    private sealed record Target(DrawnArgument Original, IReadOnlyList<DrawnArgument> Siblings, string? Owner = null, List<string>? Names = null);

    /// <summary>Two values next to each other, of which only one fails.</summary>
    private readonly record struct Limit(Variation Fails, Variation Passes);

    /// <param name="nodes">The smallest failing example.</param>
    /// <param name="run">Runs the test for at most the given time.</param>
    /// <param name="timeLimit">When to stop. An argument that isn't finished by then gets no remark.</param>
    /// <param name="constants">The constants in the code under test, which can be the exceptions.</param>
    internal static async Task<Explanation> ExplainAsync(
        IReadOnlyList<IRNode> nodes, Func<ConjectureData, TimeSpan, ValueTask<Effect>> run, TimeSpan timeLimit, CodeConstants? constants = null)
    {
        FailureExplainer explainer = new(nodes, run, timeLimit, constants);
        string? summary = null;
        try
        {
            summary = await explainer.ExplainAsync();
        }
        catch (ShrinkTimeLimitException)
        {
            // What is known so far is still true.
        }

        return new(explainer.remarks, summary);
    }

    private async Task<string?> ExplainAsync()
    {
        if (nodes.Count == 0)
        {
            return null;
        }

        (var effect, arguments) = await Run(NoChange);
        if (effect != Effect.SameFailure)
        {
            return null;
        }

        for (var i = 0; i < arguments.Count; i++)
        {
            if (arguments[i].End > arguments[i].Start && (await Describe(new(arguments[i], arguments)) ?? await DescribeParts(arguments[i])) is { } remark)
            {
                remarks[i] = remark;
            }
        }

        return free.Count > 1 && await PassesWhenChangedTogether()
            ? $"These {(free.Keys.All(static path => !path.Contains('.')) ? "arguments" : "values")} were changed one at a time. The test can pass when they change together."
            : null;
    }

    /// <summary>Says for the parts of a value which other ones fail, such as <c>Total: fails above 100; Id, Name: every value tried fails</c>.</summary>
    private async Task<string?> DescribeParts(DrawnArgument whole)
    {
        List<(string Name, string Remark)> found = [];
        await AddParts(whole, "", whole.Names);
        var decisive = found.Where(static part => part.Remark != EveryValueFails).Select(static part => $"{part.Name}: {part.Remark}");
        var others = found.Where(static part => part.Remark == EveryValueFails).Select(static part => part.Name).ToList();
        return found.Count == 0 ? null
            : string.Join("; ", others.Count == 0 ? decisive : decisive.Append($"{string.Join(", ", others)}: {EveryValueFails}"));

        async Task AddParts(DrawnArgument owner, string prefix, TupleNames? names)
        {
            List<DrawnArgument> parts = [.. FindParts(owner, owner.Parts)];
            foreach (var part in parts)
            {
                // A part that isn't in the object under any name can't be told apart from the others in the message.
                Target target = new(part, parts, owner.Path, NamesOf(owner, part));
                if (part.End == part.Start || target.Names!.Count == 0 || partCount == MaxParts)
                {
                    continue;
                }

                partCount++;
                var remark = await Describe(target);
                if (target.Names.Count == 0)
                {
                    free.Remove(part.Path);
                    continue;
                }

                (var path, var inner) = owner.Members.First(m => m.Path == target.Names[0]).Rename(names);
                var name = prefix + path;
                if (remark is not null)
                {
                    found.Add((name, remark));
                }
                else
                {
                    await AddParts(part, name + ".", inner);
                }
            }
        }
    }

    /// <summary>
    /// The parts to describe. C# puts the first values of <c>from … from … select</c> in an object of its own, which isn't in the
    /// result. Its parts are.
    /// </summary>
    private static IEnumerable<DrawnArgument> FindParts(DrawnArgument owner, IReadOnlyList<DrawnArgument> parts)
    {
        return parts.SelectMany(part => part.Parts.Count == 0 || NamesOf(owner, part).Count > 0 ? [part] : FindParts(owner, part.Parts));
    }

    private static List<string> NamesOf(DrawnArgument owner, DrawnArgument part)
    {
        return [.. owner.Members.Where(m => Experiment.IsSame(m.Value, part.Value)).Select(static m => m.Path)];
    }

    private async Task<string?> Describe(Target target)
    {
        var smallest = target.Original;
        List<Variation> variations = [];
        await TryLikelyValues(target, variations);

        var failures = 0;
        for (var attempt = 0; attempt < MaxAttempts && failures < EnoughFailures && target.Names?.Count != 0 && !IsDecided(); attempt++)
        {
            var variation = await Try(target);
            variations.Add(variation);
            failures += variation.Fails ? 1 : 0;
        }

        if (variations.TrueForAll(v => v.Fails || !v.IsKnown))
        {
            if (failures < EnoughFailures)
            {
                return null;
            }

            free.Add(smallest.Path, smallest.End);
            return EveryValueFails;
        }

        return smallest.Number is not null ? DescribeException(variations) ?? await DescribeLimits(target, variations)
            : SizeDecides(smallest, variations) ? DescribeSize(smallest, variations)
            : null;

        bool IsDecided()
        {
            return variations.Exists(v => v.IsKnown && !v.Fails)
                && (smallest.Number is not null ? variations.Count >= EnoughForLimits
                    : variations.Count >= EnoughFailures || !SizeDecides(smallest, variations));
        }
    }

    private async Task TryLikelyValues(Target target, List<Variation> variations)
    {
        // A test that compares two arguments may pass when they are equal.
        var argument = target.Original;
        foreach (var other in target.Siblings)
        {
            if (other.Path == argument.Path || other.Value?.GetType() != argument.Value?.GetType())
            {
                continue;
            }

            IRNode[] candidate = [.. nodes.Take(argument.Start), .. nodes.Take(other.End).Skip(other.Start), .. nodes.Skip(argument.End)];
            (var effect, var drawn) = await Run(NoChange, candidate);
            if (Find(drawn, target) is { } changed)
            {
                variations.Add(new(effect, changed));
            }
        }

        // Random elements often have what the failure really needs, such as a list with at least two items. Then the size alone isn't enough.
        if (argument.Size > 0)
        {
            (var effect, var drawn) = await Run(new Dictionary<string, int> { [argument.Path] = argument.End }, simplestAfter: nodes[argument.Start].Value);
            if (Find(drawn, target) is { } changed)
            {
                variations.Add(new(effect, changed));
            }
        }

        if (argument.Number is { } number)
        {
            var unit = number.Units[0];
            BigInteger[] likely = [number.Value - unit, number.Value + unit, number.Value - number.Step, number.Value + number.Step, -number.Value];
            foreach (var position in likely.Distinct())
            {
                variations.Add(await Try(target, position));
            }
        }
    }

    /// <summary>A remark when only one value doesn't fail, and values on both sides of it do.</summary>
    private static string? DescribeException(List<Variation> variations)
    {
        var known = variations.Where(v => v.IsKnown && v.Position is not null).ToList();
        var others = known.Where(v => !v.Fails).DistinctBy(v => v.Position).ToList();
        if (others.Count != 1 || known.Count(v => v.Fails) < EnoughForLimits / 2)
        {
            return null;
        }

        var exception = others[0];
        return known.Exists(v => v.Fails && v.Position < exception.Position) && known.Exists(v => v.Fails && v.Position > exception.Position)
            ? $"every value tried {Fails(exception)}, except {Show(exception)}"
            : null;
    }

    private async Task<string?> DescribeLimits(Target target, List<Variation> variations)
    {
        Variation smallest = new(Effect.SameFailure, target.Original);
        var others = variations.Where(v => v.IsKnown && !v.Fails && v.Position is not null).ToList();
        var below = others.Where(v => v.Position < smallest.Position).ToList();
        var above = others.Where(v => v.Position > smallest.Position).ToList();
        Limit? low = below.Count > 0 ? await FindLimit(target, new(smallest, below.MaxBy(v => v.Position)), variations) : null;
        Limit? high = above.Count > 0 ? await FindLimit(target, new(smallest, above.MinBy(v => v.Position)), variations) : null;

        // All values that fail must be between the limits, and all others outside of them.
        var isExact = variations.TrueForAll(v => !v.IsKnown || v.Position is null
            || v.Fails == (!(v.Position <= low?.Passes.Position) && !(v.Position >= high?.Passes.Position)));
        if (!isExact)
        {
            return null;
        }

        var isMoment = smallest.Argument.Number!.Kind == NumberKind.Moment;
        return (low, high) switch
        {
            ({ } l, { } h) when l.Fails.Position == h.Fails.Position =>
                $"{Show(l.Passes)} and {Show(h.Passes)} {(l.Passes.Effect == Effect.Passes && h.Passes.Effect == Effect.Passes ? "pass" : "don't fail like this")}",
            ({ } l, { } h) => $"{Fails(l.Passes, h.Passes)} {From(l)} {(PassesIsRounder(h) ? "and " : PassesIsRounder(l) ? "and up " : "")}{To(h)}",
            ({ } l, null) when l.Fails.Argument.Number!.IsHighest => $"only this value {Fails(l.Passes)}",
            (null, { } h) when h.Fails.Argument.Number!.IsLowest => $"only this value {Fails(h.Passes)}",
            ({ } l, null) => $"{Fails(l.Passes)} {From(l)}{(PassesIsRounder(l) ? "" : isMoment ? " on" : " up")}",
            (null, { } h) => $"{Fails(h.Passes)} {(PassesIsRounder(h) ? "" : "up ")}{To(h)}",
            _ => null,
        };

        string From(Limit limit)
        {
            return PassesIsRounder(limit) ? $"{(isMoment ? "after" : "above")} {Show(limit.Passes)}" : $"from {Show(limit.Fails)}";
        }

        string To(Limit limit)
        {
            return PassesIsRounder(limit) ? $"{(isMoment ? "before" : "below")} {Show(limit.Passes)}" : $"to {Show(limit.Fails)}";
        }
    }

    // 1000.0000000000001 is only the first double above the real limit.
    private static bool PassesIsRounder(Limit limit)
    {
        return limit.Fails.Argument.Number!.Kind != NumberKind.Whole && Show(limit.Passes).Length < Show(limit.Fails).Length;
    }

    /// <summary>
    /// Moves the two sides of <paramref name="limit"/> toward each other until nothing is between them. It looks at round
    /// numbers first, and stops when the limit is right next to one.
    /// </summary>
    private async Task<Limit> FindLimit(Target target, Limit limit, List<Variation> variations)
    {
        BigInteger? triedAfterPasses = null;
        BigInteger? triedBeforeFails = null;
        foreach (var unit in limit.Fails.Argument.Number!.Units)
        {
            while (await TryBetween(unit) is { } middle)
            {
                limit = middle.Fails ? limit with { Fails = middle } : limit with { Passes = middle };
            }

            if (unit.IsOne)
            {
                break;
            }

            var direction = limit.Fails.Position > limit.Passes.Position ? 1 : -1;
            if (triedAfterPasses != limit.Passes.Position)
            {
                triedAfterPasses = limit.Passes.Position;
                if (await TryNew(limit.Passes.Position!.Value + (direction * limit.Passes.Argument.Number!.Step)) is { Fails: true } next)
                {
                    return limit with { Fails = next };
                }
            }

            if (triedBeforeFails != limit.Fails.Position)
            {
                triedBeforeFails = limit.Fails.Position;
                if (await TryNew(limit.Fails.Position!.Value - (direction * limit.Fails.Argument.Number!.Step)) is { Fails: false } next)
                {
                    return limit with { Passes = next };
                }
            }
        }

        return limit;

        async Task<Variation?> TryBetween(BigInteger unit)
        {
            var from = BigInteger.Min(limit.Fails.Position!.Value, limit.Passes.Position!.Value);
            var to = BigInteger.Max(limit.Fails.Position.Value, limit.Passes.Position.Value);
            var middle = from + ((to - from) / 2);
            var candidate = middle - (((middle % unit) + unit) % unit);
            if (candidate <= from)
            {
                candidate += unit;
            }

            for (var i = 0; i < MaxNeighbors && candidate < to; i++, candidate += unit)
            {
                if (await TryNew(candidate) is { } variation)
                {
                    return variation;
                }
            }

            return null;
        }

        // Only a value between the two sides brings them closer.
        async Task<Variation?> TryNew(BigInteger position)
        {
            if (!IsBetween(position))
            {
                return null;
            }

            var variation = await Try(target, position);
            if (!variation.IsKnown || variation.Position is not { } actual || !IsBetween(actual))
            {
                return null;
            }

            variations.Add(variation);
            return variation;
        }

        bool IsBetween(BigInteger position)
        {
            return (position > limit.Passes.Position && position < limit.Fails.Position)
                || (position < limit.Passes.Position && position > limit.Fails.Position);
        }
    }

    private static bool SizeDecides(DrawnArgument smallest, List<Variation> variations)
    {
        return smallest.Size is { } size && variations.TrueForAll(v => !v.IsKnown
            || v.Fails == (size == 0 ? v.Argument.Size == 0 : v.Argument.Size >= size));
    }

    private static string? DescribeSize(DrawnArgument smallest, List<Variation> variations)
    {
        var fails = Fails([.. variations.Where(v => !v.Fails)]);
        return smallest.Size == 0 ? $"{fails} only when empty"
            : variations.Count(v => v.Fails) < 5 ? null
            : smallest.Size == 1 ? $"{fails} unless empty"
            : $"{fails} with {smallest.Size} or more {(smallest.Value is string ? "characters" : "items")}";
    }

    private static string Fails(params Variation[] others)
    {
        return Array.Exists(others, v => v.Effect == Effect.OtherFailure) ? "fails like this" : "fails";
    }

    private static string Show(Variation variation)
    {
        // Dividing removes the zeros at the end of 10.00, which say nothing about a limit.
        return ValueDisplay.Format(variation.Argument.Value is decimal number ? number / 1.0000000000000000000000000000m : variation.Argument.Value);
    }

    private async Task<bool> PassesWhenChangedTogether()
    {
        var failures = 0;
        for (var attempt = 0; attempt < MaxAttempts && failures < EnoughFailures; attempt++)
        {
            switch ((await Run(free)).Effect)
            {
                case Effect.SameFailure:
                    failures++;
                    break;
                case Effect.Passes:
                    return true;
            }
        }

        return false;
    }

    private async Task<Variation> Try(Target target, BigInteger? position = null)
    {
        (var effect, var drawn) = await Run(new Dictionary<string, int> { [target.Original.Path] = target.Original.End }, position: position);
        return Find(drawn, target) is { } changed ? new(effect, changed) : new(Effect.Unknown, default);
    }

    /// <summary>
    /// Finds a changed argument or part. The name of a part must have the new value too, or it belongs to another one that was equal.
    /// A part has no name left when another part depends on it, such as an end that comes after a start: both would change.
    /// </summary>
    private DrawnArgument? Find(IReadOnlyList<DrawnArgument> drawn, Target target)
    {
        DrawnArgument? owner = null;
        var candidates = drawn;
        DrawnArgument? found = null;
        var originals = arguments;
        foreach (var index in target.Original.Path.Split('.').Select(int.Parse))
        {
            if (index >= candidates.Count)
            {
                return null;
            }

            if (found is not null && !HaveSameOthers(originals, candidates, index))
            {
                target.Names?.Clear();
                return null;
            }

            found = candidates[index];
            owner = found.Value.Path == target.Owner ? found : owner;
            originals = originals[index].Parts;
            candidates = candidates[index].Parts;
        }

        target.Names?.RemoveAll(name => !owner!.Value.Members.Any(m => m.Path == name && Experiment.IsSame(m.Value, found!.Value.Value)));
        return found;

        static bool HaveSameOthers(IReadOnlyList<DrawnArgument> originals, IReadOnlyList<DrawnArgument> drawn, int changed)
        {
            return originals.Count == drawn.Count
                && Enumerable.Range(0, drawn.Count).All(i => i == changed || ValueParts.HaveSameContent(originals[i].Value, drawn[i].Value));
        }
    }

    private async Task<(Effect Effect, IReadOnlyList<DrawnArgument> Arguments)> Run(
        IReadOnlyDictionary<string, int> redrawn, IReadOnlyList<IRNode>? candidate = null, BigInteger? position = null, ulong? simplestAfter = null)
    {
        var timeLeft = timeLimit - Stopwatch.GetElapsedTime(started);

        // A timer can't wait for less than a millisecond, so a slow test would start again and again.
        if (timeLeft < TimeSpan.FromMilliseconds(1))
        {
            throw new ShrinkTimeLimitException();
        }

        Experiment experiment = new(redrawn, position, simplestAfter);
        var effect = await run(ConjectureData.ForExperiment(candidate ?? nodes, experiment, random.Split(), constants), timeLeft);
        return (effect, experiment.Arguments);
    }
}