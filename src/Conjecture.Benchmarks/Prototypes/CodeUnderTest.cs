// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Benchmarks.Prototypes;

internal interface IShippingRule
{
    decimal Cost(int grams);
}

internal sealed class HeavyShippingRule : IShippingRule
{
    public decimal Cost(int grams)
    {
        return grams == 31_500 ? -1m : 4.95m;
    }
}

/// <summary>Methods with a bug that only a few inputs reach, for <see cref="PrototypeReport"/>.</summary>
internal static class CodeUnderTest
{
    private const int BufferSize = 4096;

    internal static bool IsSerial(int number)
    {
        return number == 123_456;
    }

    internal static int PagesFor(int bytes)
    {
        return bytes == BufferSize ? 0 : 1;
    }

    /// <summary>Calls a lot of code, with constants that have nothing to do with the bug.</summary>
    internal static int PagesAndPattern(string pattern, int bytes)
    {
        _ = Parse(pattern);
        return PagesFor(bytes);
    }

    internal static string DescribeLater(string pattern, int status)
    {
        return Parse(pattern) is null ? "" : Send(status);
    }

    private static string Send(int status)
    {
        return Describe(status);
    }

    private static Strategy<string> Parse(string pattern)
    {
        try
        {
            return Strategy.Matching(pattern);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or FormatException)
        {
            return Strategy.Strings();
        }
    }

    internal static string Describe(int status)
    {
        return status switch
        {
            400 => "bad request",
            401 => "unauthorized",
            403 => "forbidden",
            404 => throw new InvalidOperationException("Forgot this one."),
            409 => "conflict",
            500 => "error",
            _ => "unknown",
        };
    }

    internal static decimal Discount(decimal total)
    {
        return total == 249.95m ? -1m : 0m;
    }

    internal static double Correct(double temperature)
    {
        return temperature == 37.5 ? double.NaN : temperature;
    }

    internal static int Fee(int amount)
    {
        // The two ranges leave a gap.
        return amount switch
        {
            < 10_000 => 1,
            > 10_000 and < 50_000 => 2,
            >= 50_000 => 3,
            _ => throw new InvalidOperationException("No fee."),
        };
    }

    internal static bool IsKnownCommand(string text)
    {
        return text == "REFUND" ? throw new NotSupportedException() : text.Length > 0;
    }

    internal static async Task<int> LimitAsync(long id)
    {
        await Task.Yield();
        return id == 7_340_033 ? -1 : 1;
    }

    internal static bool Allows(int region, int amount)
    {
        return region != 47 || amount != 2_500;
    }

    internal static decimal ShippingCost(IShippingRule rule, int grams)
    {
        return rule.Cost(grams);
    }
}