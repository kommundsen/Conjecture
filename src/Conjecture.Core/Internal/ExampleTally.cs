// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Conjecture.Internal;

/// <summary>How many examples have a label, and the lowest share that is enough.</summary>
/// <param name="Count">How many examples have it.</param>
/// <param name="AtLeast">The lowest share that is enough.</param>
/// <param name="Skipped">How many examples that were skipped as a known bug asked about it, whether they have it or not.</param>
internal readonly record struct LabelCount(long Count, double AtLeast, long Skipped);

/// <summary>How many examples could fail because of a known bug, and how many did.</summary>
internal readonly record struct KnownBugCount(long Possible, long Failed);

/// <summary>Counts what kinds of examples a test got, and decides whether a label is too rare.</summary>
/// <param name="extraTime">How long to run more examples for, unless the first ones took longer.</param>
internal sealed class ExampleTally(TimeSpan extraTime)
{
    /// <summary>
    /// No more examples are added after this many. A share is then known to about a fifth of the wanted one, when that is 10%.
    /// </summary>
    internal const int MostExamples = 12_800;

    private const int MostLabels = 20;
    private const int MostArguments = 20;

    /// <summary>How many parts of one argument are shown, such as the properties of a record.</summary>
    private const int MostParts = 5;

    private const int MostKnownBugs = 20;

    // A wrong answer is less likely than one in 10^9.
    private static readonly double Certain = Math.Log(1e9);

    private readonly Dictionary<string, LabelCount> labels = [];
    private readonly OrderedDictionary<string, ArgumentTally> arguments = [];
    private readonly OrderedDictionary<string, KnownBugCount> knownBugs = [];
    private long rejectedAsKnown;
    private int limitedSize;
    private readonly long started = Stopwatch.GetTimestamp();
    private TimeSpan? stopAfter;
    private long nextCheck;

    /// <summary>With <see cref="ConjectureSettings.Duration"/>, a quick test runs billions of examples in an hour.</summary>
    internal long ExampleCount { get; private set; }

    /// <summary>
    /// Whether a call could fail in <c>Property.ForAllFaults</c> in at least one example, or <see langword="null"/> if none used it.
    /// </summary>
    internal bool? HadFaults { get; private set; }

    internal void Add(ConjectureData data)
    {
        ExampleCount++;
        if (data.HadFaults is { } hadFaults)
        {
            HadFaults = hadFaults || HadFaults is true;
        }

        limitedSize = Math.Max(limitedSize, data.LimitedSize);
        AddKnownBugs(data, failed: null);
        AddLabels(data, isSkipped: false);

        foreach ((var name, var kind) in data.ArgumentKinds)
        {
            if (!arguments.TryGetValue(name, out var argument))
            {
                argument = new(name);
                arguments.Add(name, argument);
            }

            argument.Add(kind);
        }
    }

    /// <summary>Counts an example that is rejected because of the known bug <paramref name="failed"/>, or one that passed.</summary>
    internal void AddKnownBugs(ConjectureData data, string? failed)
    {
        if (failed is not null)
        {
            rejectedAsKnown++;
            AddLabels(data, isSkipped: true);
        }

        foreach ((var name, var bug) in data.KnownBugs ?? ReadOnlyDictionary<string, KnownBug>.Empty)
        {
            var known = knownBugs.GetValueOrDefault(name);
            knownBugs[name] = new(known.Possible + (bug.IsPossible ? 1 : 0), known.Failed + (name == failed || data.SkippedBugs.Contains(name) ? 1 : 0));
        }
    }

    private void AddLabels(ConjectureData data, bool isSkipped)
    {
        foreach ((var name, var label) in data.Labels)
        {
            var known = labels.GetValueOrDefault(name);
            labels[name] = new(
                known.Count + (label.Applies ? 1 : 0),
                Math.Max(known.AtLeast, label.AtLeast),
                known.Skipped + (isSkipped ? 1 : 0));
        }
    }

    /// <summary>
    /// Whether more examples are needed to tell if a label is too rare. A share that is only a bit too low can be chance, so
    /// it is looked at again each time the number of examples has doubled.
    /// </summary>
    internal bool NeedsMore()
    {
        var elapsed = Stopwatch.GetElapsedTime(started);
        var isOver = ExampleCount >= MostExamples || elapsed > stopAfter;
        if (!isOver && ExampleCount < nextCheck)
        {
            return true;
        }

        if (isOver || !labels.Values.Any(IsBelow) || labels.Values.Any(IsTooRare))
        {
            return false;
        }

        stopAfter ??= elapsed + (elapsed > extraTime ? elapsed : extraTime);
        nextCheck = Math.Min(ExampleCount * 2, MostExamples);
        return true;
    }

    /// <summary>Describes the first label that is too rare, or returns <see langword="null"/>.</summary>
    internal string? DescribeTooRare()
    {
        return DescribeFirst(IsTooRare) is { } text ? $"{text} Change the strategy so that it comes up more often." : null;
    }

    /// <summary>Describes the first label that may be too rare, or returns <see langword="null"/>.</summary>
    internal string? DescribeUncertain()
    {
        return DescribeFirst(label => IsBelow(label) && !IsTooRare(label)) is { } text
            ? $"{text} That can be chance, so the test doesn't fail. A larger MaxExamples gives a clearer answer."
            : null;
    }

    internal string Describe(long rejected)
    {
        StringBuilder text = new();
        rejected -= rejectedAsKnown;
        text.Append(CultureInfo.InvariantCulture, $"Tested {Amount.Of(ExampleCount, "example")}");
        text.Append(rejected > 0 ? string.Create(CultureInfo.InvariantCulture, $", and rejected {rejected} more.") : ".");
        var described = arguments.Values.Select(static argument => (argument.Name, Kinds: argument.Describe())).Where(static a => a.Kinds is not null).ToList();
        var describedCount = described.Count;
        var shown = described.GroupBy(static a => a.Name.Split('.')[0])
            .SelectMany(static argument => argument.OrderBy(static part => part.Name.Count(static c => c == '.')).Take(MostParts))
            .Select(static part => part.Name)
            .ToHashSet();
        described = [.. described.Where(a => shown.Contains(a.Name)).Take(MostArguments)];
        foreach ((var name, var kinds) in described)
        {
            text.AppendLine().Append(CultureInfo.InvariantCulture, $"  {name}: {kinds}");
        }

        if (describedCount > described.Count)
        {
            text.AppendLine().Append(CultureInfo.InvariantCulture, $"  and {describedCount - described.Count} more values");
        }

        foreach ((var name, var label) in labels.Take(MostLabels))
        {
            text.AppendLine().Append(CultureInfo.InvariantCulture, $"  {name}: {DescribeCount(label.Count, Total(label))}");
        }

        if (labels.Count > MostLabels)
        {
            text.AppendLine().Append(CultureInfo.InvariantCulture, $"  and {labels.Count - MostLabels} more labels");
        }

        foreach ((var name, var bug) in knownBugs.Take(MostKnownBugs))
        {
            text.AppendLine().Append(CultureInfo.InvariantCulture, $"  known bug \"{name}\": {DescribeCount(bug)}");
        }

        if (knownBugs.Count > MostKnownBugs)
        {
            text.AppendLine().Append(CultureInfo.InvariantCulture, $"  and {knownBugs.Count - MostKnownBugs} more known bugs");
        }

        if (limitedSize > 0)
        {
            text.AppendLine().Append(CultureInfo.InvariantCulture, $"  Sizes stopped at {limitedSize:N0}, although a maximum is higher, because larger examples take too long.");
        }

        return text.ToString();
    }

    private static string DescribeCount(KnownBugCount bug)
    {
        return bug switch
        {
            { Failed: > 0 } => $"skipped {Amount.Of(bug.Failed, "failing example")}",
            { Possible: > 0 } => $"may be fixed, because {Amount.Of(bug.Possible, "example")} passed that could fail with it",
            _ => "no example could fail with it",
        };
    }

    private static string DescribeCount(long count, long total)
    {
        return count == 0 ? "never"
            : count * 100 < total ? string.Create(CultureInfo.InvariantCulture, $"{count} of {total} examples")
            : Percent(count, total);
    }

    internal static string Percent(long count, long total)
    {
        var percent = 100.0 * count / total;
        return percent < 1 ? "under 1%"
            : count < total && percent > 99 ? "over 99%"
            : string.Create(CultureInfo.InvariantCulture, $"{percent:0}%");
    }

    private string? DescribeFirst(Func<LabelCount, bool> matches)
    {
        foreach ((var name, var label) in labels)
        {
            if (matches(label))
            {
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"Only {100.0 * label.Count / Total(label):0.##}% of {Amount.Of(Total(label), "example")} had the label \"{name}\", but the test asks for at least {label.AtLeast * 100:0.##}%.");
            }
        }

        return null;
    }

    /// <summary>
    /// How many examples the share of a label is of. An example that was skipped as a known bug counts if it got to the label, so
    /// a label before <c>Property.KnownBug</c> sees the inputs with the bug, and one after the failing code loses nothing.
    /// </summary>
    private long Total(LabelCount label)
    {
        return ExampleCount + label.Skipped;
    }

    private bool IsBelow(LabelCount label)
    {
        return label.Count < label.AtLeast * Total(label);
    }

    /// <summary>Whether a label that comes up often enough would almost never have a count this low (the Chernoff bound).</summary>
    private bool IsTooRare(LabelCount label)
    {
        if (!IsBelow(label))
        {
            return false;
        }

        var total = Total(label);
        var share = (double)label.Count / total;
        var with = share == 0 ? 0 : share * Math.Log(share / label.AtLeast);
        var without = (1 - share) * Math.Log((1 - share) / (1 - label.AtLeast));
        return total * (with + without) > Certain;
    }
}