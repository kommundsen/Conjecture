// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Text;

namespace Conjecture.Internal;

internal static class CounterexampleFormatter
{
    internal const string ShrinkingStopped = "Shrinking was stopped because it took too long. A smaller example may exist.";
    private const int MaxRemarkColumn = 40;

    internal static string Format(IEnumerable<(string name, object value)> parameters, ulong? seed)
    {
        StringBuilder sb = new();
        foreach ((var name, var value) in parameters)
        {
            sb.AppendLine($"{name} = {value}");
        }

        AppendReproduceLine(sb, seed);
        return sb.ToString();
    }

    internal static string Format(IEnumerable<(string name, object value)> parameters, ulong? seed, int exampleCount, int shrinkCount, IReadOnlyDictionary<string, double>? targetingScores = null, bool hasAttribute = true, Explanation? explanation = null)
    {
        StringBuilder sb = new();
        sb.AppendLine($"Falsifying example found after {exampleCount} examples");
        sb.AppendLine($"Shrunk {shrinkCount} times from original");
        AppendParameters(sb, parameters, explanation);

        AppendTargetScores(sb, targetingScores);
        AppendReproduceLine(sb, seed, hasAttribute);
        return sb.ToString();
    }

    internal static string Format(
        IEnumerable<(string name, object value)> originalParameters,
        IEnumerable<(string name, object value)> shrunkParameters,
        ulong? seed,
        int exampleCount,
        int shrinkCount,
        IReadOnlyDictionary<string, double>? targetingScores = null,
        Explanation? explanation = null)
    {
        StringBuilder sb = new();
        sb.AppendLine($"Falsifying example found after {exampleCount} examples (shrunk {shrinkCount} times)");
        AppendParameters(sb, originalParameters, shrinkCount == 0 ? explanation : null);

        if (shrinkCount > 0)
        {
            sb.AppendLine("Minimal counterexample:");
            AppendParameters(sb, shrunkParameters, explanation);
        }

        AppendTargetScores(sb, targetingScores);
        AppendReproduceLine(sb, seed);
        return sb.ToString();
    }

    internal static string FormatExplicit(IEnumerable<(string name, object? value)> parameters, Exception failure)
    {
        StringBuilder sb = new();
        sb.AppendLine("Explicit example failed:");
        foreach ((var name, var value) in parameters)
        {
            sb.AppendLine($"  {name} = {ValueDisplay.Format(value)}");
        }

        sb.Append(failure.Message);
        return sb.ToString();
    }

    private static void AppendParameters(StringBuilder sb, IEnumerable<(string name, object value)> parameters, Explanation? explanation)
    {
        var lines = parameters.Select(static p => $"{p.name} = {ValueDisplay.Format(p.value)}").ToList();

        // One long value must not push the other remarks off the screen.
        var width = lines.Where((line, i) => line.Length <= MaxRemarkColumn && explanation?.Remarks.ContainsKey(i) == true)
            .Select(static line => line.Length)
            .DefaultIfEmpty()
            .Max();
        for (var i = 0; i < lines.Count; i++)
        {
            sb.AppendLine(explanation?.Remarks.GetValueOrDefault(i) is { } remark ? $"{lines[i].PadRight(width)}  // {remark}" : lines[i]);
        }

        if (explanation?.Summary is { } summary)
        {
            sb.AppendLine(summary);
        }
    }

    private static void AppendTargetScores(StringBuilder sb, IReadOnlyDictionary<string, double>? scores)
    {
        if (scores is null || scores.Count == 0)
        {
            return;
        }

        sb.AppendLine("Target scores:");
        foreach (var label in scores.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            sb.AppendLine($"  {label} = {scores[label].ToString("F4", CultureInfo.InvariantCulture)}");
        }
    }

    internal static void AppendReproduceLine(StringBuilder sb, ulong? seed, bool hasAttribute = true)
    {
        if (seed is null)
        {
            sb.Append("Saved by an earlier run. Run the test again to reproduce it.");
            return;
        }

        sb.Append("Reproduce with: ");
        sb.Append(hasAttribute ? $"[PropertyTest(Seed = 0x{seed:X})]" : $"new ConjectureSettings {{ Seed = 0x{seed:X} }}");
    }

    /// <summary>Adds what the smallest failing example threw, and whether shrinking ran out of time.</summary>
    internal static void AppendFailure(StringBuilder sb, TestRunResult result)
    {
        if (result.ShrinkingStopped)
        {
            sb.AppendLine().Append(ShrinkingStopped);
        }

        if (result.Failure is { } failure)
        {
            sb.AppendLine().Append(failure.GetType().FullName).Append(": ").Append(failure.Message);
        }
    }
}