// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Text;

namespace Conjecture.Internal;

/// <summary>Writes the messages of <c>Property.ForAllSizes</c>.</summary>
internal static class GrowthReport
{
    private const double HighestLinear = 1.5;
    private const double HighestQuadratic = 2.5;
    private const double HighestCubic = 3.5;
    private const int MostPoints = 4;

    internal static double HighestPower(Growth limit)
    {
        return limit == Growth.Linear ? HighestLinear : HighestQuadratic;
    }

    /// <summary>The message when a method calls itself for each item, and has no limit.</summary>
    internal static string Format<T>(DepthResult<T> result, ulong? seed)
    {
        StringBuilder sb = new();
        sb.AppendLine("A larger input ends the process with a stack overflow, because the calls get deeper with each item.");
        AppendTable(sb, result.Points.TakeLast(MostPoints).Select(p => (p.Size, p.Bytes / 1024.0)), "#,0", "KB of the stack");
        var fullAt = (int)(1024 * 1024 / result.BytesPerItem);
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"About {RoundDown(fullAt):N0} items fill a stack of 1 MB, and most threads have 1 to 8 MB."));
        sb.AppendLine("If the input is never that deep, pass options: new() { AllowDeepCalls = true }.");
        return Finish(sb, result.Shape.Description is { } input ? $"Input: {input}" : null, seed);
    }

    private static int RoundDown(int number)
    {
        var unit = (int)Math.Pow(10, Math.Max(0, (int)Math.Log10(number) - 1));
        return number / unit * unit;
    }

    internal static string Format<T>(GrowthResult<T> result, Growth limit, ulong? seed)
    {
        StringBuilder sb = new();
        var points = ChoosePoints(result);

        sb.AppendLine($"The time grows too fast: about {Describe(result)}, but Growth.{limit} is allowed.");
        AppendPoints(sb, points);
        sb.AppendLine(result.IsExplosive
            ? "A few more items multiply the time."
            : string.Create(CultureInfo.InvariantCulture, $"Twice as many items take about {Math.Pow(2, ShownPower(points, limit) ?? result.Power):0.0} times as long."));
        return Finish(sb, result.Shape.Description is { } input ? $"Input: {input}{(result.Sample is { } sample ? $", such as {sample}" : "")}" : null, seed);
    }

    /// <summary>
    /// What the last two rows show, so that the message agrees with them. The other work of a method hides a part of the growth in small
    /// inputs. Not used to name the growth, because a full cache or a garbage collection can make a single row slower.
    /// </summary>
    private static double? ShownPower(List<(int Size, double Nanoseconds)> points, Growth limit)
    {
        return points.Count > 1 && GrowthResult<object>.PowerBetween(points[^2], points[^1]) is var shown && shown > HighestPower(limit) ? shown : null;
    }

    internal static string FormatException(RunFailedException exception, ulong? seed)
    {
        StringBuilder sb = new();
        sb.AppendLine($"{exception.Thrower} threw an exception with {Amount.Of(exception.Size, "item")}, so the time can't be measured{(exception.Input is null ? "." : ":")}");
        return Finish(sb, exception.Input, seed);
    }

    /// <summary>The summary of a check that passed.</summary>
    internal static string FormatPassed(int largestSize, Growth limit, ulong? seed)
    {
        StringBuilder sb = new();
        sb.AppendLine(string.Create(
            CultureInfo.InvariantCulture, $"Tested sizes from {GrowthMeter<object>.SmallestSize} to {largestSize:N0}. The time didn't grow faster than Growth.{limit}."));
        return Finish(sb, null, seed);
    }

    /// <summary>The message when a call never ended.</summary>
    /// <param name="call">The call.</param>
    /// <param name="limit">How long it took at least.</param>
    /// <param name="input">All items, or <see langword="null"/> when the test makes the input itself.</param>
    /// <param name="part">A part of the items that takes too long as well, if one was found.</param>
    /// <param name="partLimit">How long that part took at least.</param>
    /// <param name="seed">What the items came from.</param>
    internal static string FormatHang<T>(WatchedCall<T> call, TimeSpan limit, Array? input, Array? part, TimeSpan partLimit, ulong? seed)
    {
        StringBuilder sb = new();
        sb.AppendLine($"{call.Caller} didn't finish within {Seconds(limit)} with {Amount.Of(call.Size, "item")}. It never ends, or it is far too slow for this input.");
        sb.AppendLine("The call can't be stopped, so it goes on until the test process ends, and can slow down other tests.");
        if (part is not null)
        {
            sb.AppendLine($"{part.Length} of the items {(part.Length == 1 ? "is" : "are")} enough: the call didn't finish within {Seconds(partLimit)} either.");
        }

        return Finish(sb, (part ?? input) is { } shown ? $"Input: {ValueDisplay.Format(shown)}" : null, seed);

        static string Seconds(TimeSpan time)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{time.TotalSeconds:0.#} seconds");
        }
    }

    /// <summary>Ends the message. Both are missing when the test makes the input itself: nothing was random then.</summary>
    private static string Finish(StringBuilder sb, string? input, ulong? seed)
    {
        if (input is not null)
        {
            sb.AppendLine(input);
        }

        if (seed is { } value)
        {
            sb.Append(CultureInfo.InvariantCulture, $"Reproduce with: new GrowthOptions {{ Seed = 0x{value:X} }}");
        }

        return sb.ToString().TrimEnd();
    }

    private static string Describe<T>(GrowthResult<T> result)
    {
        return result switch
        {
            { IsExplosive: true } => "exponential",
            { Power: <= HighestQuadratic } => "quadratic",
            { Power: <= HighestCubic } => "cubic",
            _ => string.Create(CultureInfo.InvariantCulture, $"n to the power of {result.Power:0.0}"),
        };
    }

    /// <summary>The largest size, and up to three smaller ones that are at least four times as far apart, or the last ones of an exponential one.</summary>
    private static List<(int Size, double Nanoseconds)> ChoosePoints<T>(GrowthResult<T> result)
    {
        if (result.IsExplosive)
        {
            return [.. result.Points.TakeLast(MostPoints)];
        }

        var chosen = new List<(int Size, double Nanoseconds)> { result.Points[^1] };
        while (chosen.Count < MostPoints && result.Points.LastOrDefault(p => p.Size * 4 <= chosen[^1].Size) is { Size: > 0 } smaller)
        {
            chosen.Add(smaller);
        }

        chosen.Reverse();
        return chosen;
    }

    private static void AppendPoints(StringBuilder sb, List<(int Size, double Nanoseconds)> points)
    {
        AppendTable(sb, points.Select(p => (p.Size, p.Nanoseconds / 1_000_000)), "0.000", "ms");
    }

    private static void AppendTable(StringBuilder sb, IEnumerable<(int Size, double Amount)> rows, string format, string unit)
    {
        List<(string Size, string Amount)> lines = [.. rows.Select(row => (
            row.Size.ToString("N0", CultureInfo.InvariantCulture),
            row.Amount.ToString(format, CultureInfo.InvariantCulture)))];
        var sizeWidth = lines.Max(line => line.Size.Length);
        var amountWidth = lines.Max(line => line.Amount.Length);
        foreach ((var size, var amount) in lines)
        {
            sb.AppendLine($"  {size.PadLeft(sizeWidth)} items  {amount.PadLeft(amountWidth)} {unit}");
        }
    }
}