// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace Conjecture.Internal;

internal readonly record struct LabelledExample(string Label, bool Applies, double AtLeast);

internal enum LabelRule
{
    /// <summary>Compares the share in the examples that ran anyway.</summary>
    Plain,

    /// <summary>Runs more examples until the share is certain, like <c>checkCoverage</c> of QuickCheck.</summary>
    Certain,

    /// <summary>Runs more examples only when the share is too low, until that is certain.</summary>
    WhenBelow,
}

/// <summary>Prototype. Counts what kinds of examples a test got.</summary>
internal sealed class ExampleTally(LabelRule rule, int maxExamples)
{
    // QuickCheck accepts one wrong answer in 10^9, and a share that is at least 90% of the wanted one.
    private const double Deviations = 6;
    private const double Tolerance = 0.9;
    private const int MostRounds = 256;

    private readonly Dictionary<string, (int Count, double AtLeast)> labels = [];
    private readonly List<SortedDictionary<int, (string Name, int Count)>> arguments = [];
    private readonly long mostExamples = maxExamples * (long)MostRounds;
    private long nextCheck = maxExamples;

    internal int ExampleCount { get; private set; }

    internal void Add(ConjectureData data)
    {
        ExampleCount++;
        foreach (var example in data.Labels)
        {
            var count = labels.GetValueOrDefault(example.Label).Count;
            labels[example.Label] = (count + (example.Applies ? 1 : 0), example.AtLeast);
        }

        for (var i = 0; i < data.Arguments.Count; i++)
        {
            if (arguments.Count == i)
            {
                arguments.Add([]);
            }

            if (KindOf(data.Arguments[i].Value) is (var order, { } name))
            {
                arguments[i][order] = (name, arguments[i].GetValueOrDefault(order).Count + 1);
            }
        }
    }

    /// <summary>Whether more examples are needed to know if a label is too rare. Looks at it again each time the count has doubled.</summary>
    internal bool NeedsMore()
    {
        if (rule == LabelRule.Plain || labels.Count == 0 || nextCheck >= mostExamples)
        {
            return false;
        }

        if (ExampleCount < nextCheck)
        {
            return true;
        }

        if (labels.Values.All(IsKnown))
        {
            return false;
        }

        nextCheck *= 2;
        return true;
    }

    internal string? FindMissing()
    {
        foreach ((var label, (var count, var atLeast)) in labels)
        {
            var isMissing = rule == LabelRule.Plain ? count < atLeast * ExampleCount : Limit(count, 1) < atLeast;
            if (isMissing)
            {
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"Only {Percent(count)} of {ExampleCount} examples had \"{label}\", but the test asks for at least {atLeast * 100:0.##}%. Change the strategy so that it comes up more often.");
            }
        }

        return null;
    }

    internal string Describe(int rejected, IReadOnlyList<string> names)
    {
        StringBuilder text = new();
        text.Append(CultureInfo.InvariantCulture, $"Tested {ExampleCount} examples{(rejected > 0 ? $", and {rejected} more were rejected" : "")}.");
        for (var i = 0; i < arguments.Count; i++)
        {
            text.AppendLine().Append("  ").Append(i < names.Count ? names[i] : $"argument {i + 1}").Append(": ");
            text.AppendJoin(", ", arguments[i].Values.Select(kind => $"{kind.Name} {Percent(kind.Count)}"));
        }

        foreach ((var label, (var count, _)) in labels)
        {
            text.AppendLine().Append("  ").Append(label).Append(": ").Append(Percent(count));
        }

        return text.ToString();
    }

    private bool IsKnown((int Count, double AtLeast) label)
    {
        return label.AtLeast == 0
            || (rule == LabelRule.WhenBelow && label.Count >= label.AtLeast * ExampleCount)
            || Limit(label.Count, 1) < label.AtLeast
            || Limit(label.Count, -1) >= label.AtLeast * Tolerance;
    }

    /// <summary>The highest or lowest share that fits the count (Wilson's interval).</summary>
    private double Limit(int count, int sign)
    {
        double n = ExampleCount;
        var share = count / n;
        const double squared = Deviations * Deviations;
        var margin = Deviations * Math.Sqrt((share * (1 - share) / n) + (squared / (4 * n * n)));
        return (share + (squared / (2 * n)) + (sign * margin)) / (1 + (squared / n));
    }

    private string Percent(int count)
    {
        var percent = 100.0 * count / ExampleCount;
        return count > 0 && percent < 1 ? "under 1%" : $"{percent.ToString("0", CultureInfo.InvariantCulture)}%";
    }

    private static (int Order, string? Name) KindOf(object? value)
    {
        return value switch
        {
            null => (0, "null"),
            bool flag => flag ? (2, "true") : (1, "false"),
            string text => OfSize(text.Length, "characters"),
            ICollection items => OfSize(items.Count, "items"),
            Enum member => (Convert.ToInt32(member, CultureInfo.InvariantCulture), member.ToString()),
            double number => OfNumber(double.IsNaN(number) || double.IsInfinity(number) ? null : number),
            float number => OfNumber(float.IsNaN(number) || float.IsInfinity(number) ? null : number),
            sbyte or byte or short or ushort or int or uint or long or ulong or decimal => OfNumber(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
            _ => (0, null),
        };
    }

    private static (int Order, string Name) OfSize(int size, string unit)
    {
        return size switch
        {
            0 => (1, "empty"),
            1 => (2, $"1 {unit[..^1]}"),
            <= 5 => (3, $"2 to 5 {unit}"),
            _ => (4, "more"),
        };
    }

    private static (int Order, string Name) OfNumber(double? number)
    {
        return number switch
        {
            null => (6, "NaN or infinite"),
            < -1000 => (1, "below -1000"),
            < 0 => (2, "-1000 to 0"),
            0 => (3, "0"),
            <= 1000 => (4, "0 to 1000"),
            _ => (5, "above 1000"),
        };
    }
}