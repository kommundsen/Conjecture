// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Diagnostics;

namespace Conjecture.Internal;

internal enum Outcome
{
    Fails,
    FailsDifferently,
    Passes,
    Unknown,
}

/// <summary>An argument that a test got: its nodes, its value, and its position on the number line if it is a number.</summary>
internal readonly record struct DrawnArgument(int Start, int End, object? Value, Int128? Number)
{
    internal int? Size { get; } = Value switch
    {
        string text => text.Length,
        ICollection items => items.Count,
        _ => null,
    };
}

/// <summary>A failing example in which the arguments in <paramref name="Redrawn"/> are drawn again, or replaced by <paramref name="Number"/>.</summary>
internal sealed record Experiment(
    IReadOnlyList<IRNode> Nodes,
    IReadOnlyList<DrawnArgument> Arguments,
    IReadOnlySet<int> Redrawn,
    IRandom Random,
    Int128? Number = null);

/// <summary>A remark for some of the arguments, by index, and what the experiments cost.</summary>
internal sealed record Explanation(IReadOnlyDictionary<int, string> Remarks, string? Summary, int Runs, TimeSpan Time);

/// <summary>
/// Prototype. Changes one argument of the smallest failing example at a time, to see which other values fail as well.
/// Each remark is about one argument, with the others as they are in the example.
/// </summary>
internal sealed class FailureExplainer
{
    // When this many random values all fail, fewer than 1 in 11 values pass, with 99% certainty. Hypothesis uses the same number.
    private const int EnoughFailures = 50;
    private const int EnoughForLimits = 25;
    private const int MaxAttempts = 100;

    private readonly IReadOnlyList<IRNode> nodes;
    private readonly Func<ConjectureData, ValueTask<Outcome>> run;
    private readonly bool usesConstants;
    private readonly TimeSpan timeLimit;
    private readonly long started = Stopwatch.GetTimestamp();
    private readonly SplittableRandom random;
    private readonly Dictionary<int, string> remarks = [];
    private readonly HashSet<int> free = [];
    private IReadOnlyList<DrawnArgument> arguments = [];
    private int runs;

    private FailureExplainer(IReadOnlyList<IRNode> nodes, Func<ConjectureData, ValueTask<Outcome>> run, ulong seed, bool usesConstants, TimeSpan timeLimit)
    {
        this.nodes = nodes;
        this.run = run;
        this.usesConstants = usesConstants;
        this.timeLimit = timeLimit;
        random = new((ulong)ShrinkHelper.Hash(nodes) ^ seed);
    }

    private readonly record struct Sample(Outcome Outcome, DrawnArgument Argument);

    internal static async Task<Explanation?> ExplainAsync(
        IReadOnlyList<IRNode> nodes,
        Func<ConjectureData, ValueTask<Outcome>> run,
        ulong seed,
        bool usesConstants,
        TimeSpan timeLimit)
    {
        FailureExplainer explainer = new(nodes, run, seed, usesConstants, timeLimit);
        string? summary = null;
        try
        {
            summary = await explainer.ExplainAsync();
        }
        catch (ShrinkTimeLimitException)
        {
            // What is known so far is still true.
        }

        return new(explainer.remarks, summary, explainer.runs, Stopwatch.GetElapsedTime(explainer.started));
    }

    private async Task<string?> ExplainAsync()
    {
        (var outcome, arguments) = await Run(new HashSet<int>());
        if (outcome != Outcome.Fails)
        {
            return null;
        }

        for (var i = 0; i < arguments.Count; i++)
        {
            if (arguments[i].End > arguments[i].Start && await Describe(i) is { } remark)
            {
                remarks[i] = remark;
            }
        }

        return free.Count > 1 ? await VaryTogether() : null;
    }

    private async Task<string?> Describe(int index)
    {
        List<Sample> samples = [];
        await TryOtherArguments(index, samples);

        var smallest = arguments[index];
        var failures = 0;
        for (var attempt = 0; attempt < MaxAttempts && failures < EnoughFailures; attempt++)
        {
            var sample = await Try(index);
            samples.Add(sample);
            failures += sample.Outcome == Outcome.Fails ? 1 : 0;
            if (samples.Any(s => s.Outcome is Outcome.Passes or Outcome.FailsDifferently)
                && (samples.Count >= (smallest.Number is null ? EnoughFailures : EnoughForLimits) || (smallest.Number is null && !SizeDecides(smallest, samples))))
            {
                break;
            }
        }

        if (samples.TrueForAll(s => s.Outcome is Outcome.Fails or Outcome.Unknown))
        {
            if (failures < EnoughFailures)
            {
                return null;
            }

            free.Add(index);
            return "every value tried fails";
        }

        return smallest.Number is { } number ? await DescribeLimits(index, number, samples)
            : SizeDecides(smallest, samples) ? DescribeSize(smallest, samples)
            : null;
    }

    /// <summary>Tries the values of the other arguments, because a test that compares two of them passes when they are equal.</summary>
    private async Task TryOtherArguments(int index, List<Sample> samples)
    {
        var argument = arguments[index];
        for (var other = 0; other < arguments.Count; other++)
        {
            if (other == index || arguments[other].Value?.GetType() != argument.Value?.GetType())
            {
                continue;
            }

            IRNode[] candidate = [.. nodes.Take(argument.Start), .. nodes.Take(arguments[other].End).Skip(arguments[other].Start), .. nodes.Skip(argument.End)];
            (var outcome, var drawn) = await Run(new HashSet<int>(), candidate);
            if (drawn.Count > index)
            {
                samples.Add(new(outcome, drawn[index]));
            }
        }

        if (argument.Number is { } number)
        {
            foreach (var near in new[] { number - 1, number + 1, -number })
            {
                samples.Add(await Try(index, near));
            }
        }
    }

    private async Task<string?> DescribeLimits(int index, Int128 number, List<Sample> samples)
    {
        Sample failing = new(Outcome.Fails, arguments[index]);
        var known = samples.Where(s => s.Argument.Number is not null && s.Outcome != Outcome.Unknown).ToList();
        var below = known.Where(s => s.Argument.Number < number && s.Outcome != Outcome.Fails).ToList();
        var above = known.Where(s => s.Argument.Number > number && s.Outcome != Outcome.Fails).ToList();
        (Sample Fails, Sample Passes)? low = below.Count > 0 ? await FindLimit(index, failing, below.MaxBy(s => s.Argument.Number), samples) : null;
        (Sample Fails, Sample Passes)? high = above.Count > 0 ? await FindLimit(index, failing, above.MinBy(s => s.Argument.Number), samples) : null;

        if (known.Where(s => s.Outcome != Outcome.Fails).Select(s => s.Argument.Number).Distinct().Count() == 1 && known.Count(s => s.Outcome == Outcome.Fails) >= EnoughForLimits / 2)
        {
            var exception = known.First(s => s.Outcome != Outcome.Fails);
            if (known.Any(s => s.Outcome == Outcome.Fails && s.Argument.Number < exception.Argument.Number)
                && known.Any(s => s.Outcome == Outcome.Fails && s.Argument.Number > exception.Argument.Number))
            {
                return $"every value tried fails, except {Show(exception)}";
            }
        }

        // The samples that fail must be on one side of each limit, and the others on the other side.
        foreach (var sample in samples.Where(s => s.Argument.Number is not null && s.Outcome != Outcome.Unknown))
        {
            var isInside = !(sample.Argument.Number <= low?.Passes.Argument.Number) && !(sample.Argument.Number >= high?.Passes.Argument.Number);
            if (isInside != (sample.Outcome == Outcome.Fails))
            {
                return null;
            }
        }

        return (low, high) switch
        {
            ({ } l, { } h) when l.Fails.Argument.Number == h.Fails.Argument.Number =>
                l.Passes.Outcome == Outcome.Passes && h.Passes.Outcome == Outcome.Passes
                    ? $"{Show(l.Passes)} and {Show(h.Passes)} pass"
                    : $"{Show(l.Passes)} and {Show(h.Passes)} don't fail in this way",
            ({ } l, { } h) when !IsRounder(l.Passes, l.Fails) && !IsRounder(h.Passes, h.Fails) => $"fails from {Show(l.Fails)} to {Show(h.Fails)}",
            ({ } l, { } h) => $"fails {From(l)} and {To(h)}",
            ({ } l, null) => $"fails {From(l)}",
            (null, { } h) => $"fails {To(h)}",
            _ => null,
        };

        static string From((Sample Fails, Sample Passes) limit)
        {
            return IsRounder(limit.Passes, limit.Fails) ? $"above {Show(limit.Passes)}" : $"from {Show(limit.Fails)} up";
        }

        static string To((Sample Fails, Sample Passes) limit)
        {
            return IsRounder(limit.Passes, limit.Fails) ? $"below {Show(limit.Passes)}" : $"up to {Show(limit.Fails)}";
        }

        // 1000.0000000000001 is only the first double above the real limit.
        static bool IsRounder(Sample one, Sample other)
        {
            return one.Argument.Value is double or float or Half && Show(one).Length < Show(other).Length;
        }

        static string Show(Sample sample)
        {
            return ValueDisplay.Format(sample.Argument.Value);
        }
    }

    private async Task<(Sample Fails, Sample Passes)> FindLimit(int index, Sample fails, Sample passes, List<Sample> samples)
    {
        while (Int128.Abs(fails.Argument.Number!.Value - passes.Argument.Number!.Value) > 1)
        {
            var middle = passes.Argument.Number.Value + ((fails.Argument.Number.Value - passes.Argument.Number.Value) / 2);
            Sample? found = null;

            // The strategy may not make every number.
            for (var offset = 0; offset < 4 && found is null; offset++)
            {
                var candidate = middle + offset;
                if (candidate == fails.Argument.Number || candidate == passes.Argument.Number)
                {
                    break;
                }

                var sample = await Try(index, candidate);
                found = sample.Outcome != Outcome.Unknown && sample.Argument.Number is not null ? sample : null;
            }

            if (found is not { } known)
            {
                break;
            }

            samples.Add(known);
            if (known.Outcome == Outcome.Fails)
            {
                fails = known;
            }
            else
            {
                passes = known;
            }
        }

        return (fails, passes);
    }

    private static bool SizeDecides(DrawnArgument smallest, List<Sample> samples)
    {
        return smallest.Size is { } size && samples.TrueForAll(s => s.Outcome == Outcome.Unknown
            || (s.Outcome == Outcome.Fails) == (size == 0 ? s.Argument.Size == 0 : s.Argument.Size >= size));
    }

    private static string? DescribeSize(DrawnArgument smallest, List<Sample> samples)
    {
        var what = smallest.Value is string ? "characters" : "items";
        return smallest.Size == 0 ? "fails only when empty"
            : samples.Count(s => s.Outcome == Outcome.Fails) < 5 ? null
            : smallest.Size == 1 ? "fails unless empty"
            : $"fails with {smallest.Size} or more {what}";
    }

    private async Task<string?> VaryTogether()
    {
        var failures = 0;
        for (var attempt = 0; attempt < MaxAttempts && failures < EnoughFailures; attempt++)
        {
            switch ((await Run(free)).Outcome)
            {
                case Outcome.Fails:
                    failures++;
                    break;
                case Outcome.Unknown:
                    break;
                default:
                    return "These arguments were changed one at a time. The test can pass when they change together.";
            }
        }

        return null;
    }

    private async Task<Sample> Try(int index, Int128? number = null)
    {
        (var outcome, var drawn) = await Run(new HashSet<int> { index }, number: number);
        return drawn.Count > index ? new(outcome, drawn[index]) : new(Outcome.Unknown, default);
    }

    private async Task<(Outcome Outcome, IReadOnlyList<DrawnArgument> Arguments)> Run(IReadOnlySet<int> redrawn, IReadOnlyList<IRNode>? candidate = null, Int128? number = null)
    {
        if (Stopwatch.GetElapsedTime(started) >= timeLimit)
        {
            throw new ShrinkTimeLimitException();
        }

        runs++;
        var data = ConjectureData.ForExperiment(new(candidate ?? nodes, arguments, redrawn, random.Split(), number), usesConstants);
        var outcome = await run(data);
        return (outcome, data.Arguments);
    }
}