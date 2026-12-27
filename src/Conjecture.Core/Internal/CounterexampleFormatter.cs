// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Text;

namespace Conjecture.Internal;

internal static class CounterexampleFormatter
{
    private const string ShrinkingStopped = "Shrinking was stopped because it took too long. A smaller example may exist.";
    private const int MaxRemarkColumn = 40;

    internal static string Format(IEnumerable<(string name, object value)> parameters, ulong? seed, int exampleCount, int shrinkCount, IReadOnlyDictionary<string, double>? targetingScores = null, bool hasAttribute = true, Explanation? explanation = null)
    {
        StringBuilder sb = new();
        sb.AppendLine($"Falsifying example found after {Amount.Of(exampleCount, "example")} (shrunk {Amount.Of(shrinkCount, "time")})");
        AppendParameters(sb, parameters, explanation);

        AppendTargetScores(sb, targetingScores);
        AppendReproduceLine(sb, seed, hasAttribute);
        return sb.ToString();
    }

    /// <summary>Shows an example that is no counterexample, such as one that took too long.</summary>
    internal static string FormatExample(IEnumerable<(string name, object value)> parameters, ulong seed, bool hasAttribute = true)
    {
        StringBuilder sb = new();
        AppendParameters(sb, parameters, explanation: null);
        AppendReproduceLine(sb, seed, hasAttribute);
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

        AppendException(sb, failure);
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

    /// <summary>Adds what the smallest failing example threw, and whether shrinking ended early.</summary>
    internal static void AppendFailure(StringBuilder sb, TestRunResult result)
    {
        AppendShrinkingStopped(sb, result);
        if (result.Failure is { } failure)
        {
            AppendException(sb.AppendLine(), failure);
        }
    }

    /// <summary>Enough for a message with the failure as its inner exception, because test frameworks show that one too.</summary>
    internal static void AppendShrinkingStopped(StringBuilder sb, TestRunResult result)
    {
        if (result.ShrinkingStopped)
        {
            sb.AppendLine().Append(ShrinkingStopped);
        }

        if (result.ShrinkingError is { } error)
        {
            sb.AppendLine().Append("Conjecture itself failed while it simplified this example, so a smaller one may exist. ")
                .AppendLine("Please report it at https://github.com/kommundsen/Conjecture/issues with this error:");
            AppendException(sb, error);
        }
    }

    private static void AppendException(StringBuilder sb, Exception failure)
    {
        sb.Append(failure.GetType().FullName).Append(": ").Append(failure.Message);
    }

    /// <summary>Adds the example that failed first. It comes last, because it is often long and the smallest one says more.</summary>
    internal static void AppendOriginal(StringBuilder sb, IEnumerable<(string name, object value)> parameters)
    {
        sb.AppendLine().AppendLine("Before shrinking:");
        foreach ((var name, var value) in parameters)
        {
            sb.AppendLine($"{name} = {ValueDisplay.Format(value)}");
        }

        sb.Length -= Environment.NewLine.Length;
    }
}