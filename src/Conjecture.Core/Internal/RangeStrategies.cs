// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Numerics;

namespace Conjecture.Internal;

/// <summary>
/// The strategies for <c>[StrategyRange]</c>, on a parameter and on a member of a type with <c>[GenerateStrategy]</c>.
/// <c>StrategyEmitter</c> in <c>Conjecture.Generators</c> lists the same types.
/// </summary>
internal static class RangeStrategies
{
    /// <summary>The strategy for values from <paramref name="min"/> to <paramref name="max"/>, or <see langword="null"/> if the type has no ranges.</summary>
    /// <param name="type">The type of the values.</param>
    /// <param name="min">A <see cref="long"/>, <see cref="ulong"/>, <see cref="double"/> or <see cref="string"/>.</param>
    /// <param name="max">A <see cref="long"/>, <see cref="ulong"/>, <see cref="double"/> or <see cref="string"/>.</param>
    /// <param name="moveLimits">Whether to use the closest number when the type doesn't have a limit. Otherwise it's a mistake.</param>
    internal static IGeneratableStrategy? For(Type type, object min, object max, bool moveLimits = false)
    {
        return type switch
        {
            _ when type == typeof(sbyte) => Integers<sbyte>(),
            _ when type == typeof(byte) => Integers<byte>(),
            _ when type == typeof(short) => Integers<short>(),
            _ when type == typeof(ushort) => Integers<ushort>(),
            _ when type == typeof(int) => Integers<int>(),
            _ when type == typeof(uint) => Integers<uint>(),
            _ when type == typeof(long) => Integers<long>(),
            _ when type == typeof(ulong) => Integers<ulong>(),
            _ when type == typeof(nint) => Integers<nint>(),
            _ when type == typeof(nuint) => Integers<nuint>(),
            _ when type == typeof(Int128) => Integers<Int128>(),
            _ when type == typeof(UInt128) => Integers<UInt128>(),
            _ when type == typeof(BigInteger) => Strategy.Integers(ToBigInteger(min, Math.Ceiling), ToBigInteger(max, Math.Floor)),
            _ when type == typeof(Half) => Strategy.Halves(ToNumber<Half>(min), ToNumber<Half>(max)),
            _ when type == typeof(float) => Strategy.Floats(ToNumber<float>(min), ToNumber<float>(max)),
            _ when type == typeof(double) => Strategy.Doubles(ToNumber<double>(min), ToNumber<double>(max)),
            _ when type == typeof(decimal) => Strategy.Decimals(ToNumber<decimal>(min), ToNumber<decimal>(max)),
            _ when type == typeof(DateOnly) => Strategy.DateOnlyValues(Parse<DateOnly>(min), Parse<DateOnly>(max)),
            _ when type == typeof(TimeOnly) => Strategy.TimeOnlyValues(Parse<TimeOnly>(min), Parse<TimeOnly>(max)),
            _ when type == typeof(TimeSpan) => Strategy.TimeSpans(Parse<TimeSpan>(min), Parse<TimeSpan>(max)),
            _ when type == typeof(DateTime) => Strategy.DateTimes(Parse<DateTime>(min), Parse<DateTime>(max)),
            _ when type == typeof(DateTimeOffset) => Strategy.DateTimeOffsets(Parse<DateTimeOffset>(min), Parse<DateTimeOffset>(max)),
            _ => null,
        };

        Strategy<T> Integers<T>()
            where T : IBinaryInteger<T>, IMinMaxValue<T>
        {
            return moveLimits
                ? Strategy.Integers(ToNumber<T>(min is double first ? Math.Ceiling(first) : min), ToNumber<T>(max is double last ? Math.Floor(last) : max))
                : Strategy.Integers(ToNumber<T>(min), ToNumber<T>(max));
        }

        BigInteger ToBigInteger(object limit, Func<double, double> round)
        {
            return RangeStrategies.ToBigInteger(moveLimits && limit is double number ? round(number) : limit, moveLimits);
        }

        T ToNumber<T>(object limit)
            where T : INumberBase<T>, IMinMaxValue<T>
        {
            return RangeStrategies.ToNumber<T>(limit, moveLimits);
        }
    }

    private static BigInteger ToBigInteger(object limit, bool moveLimits)
    {
        try
        {
            return AttributeValue.ToNumber<BigInteger>(limit);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            throw new ArgumentException(
                $"[{(moveLimits ? "Range" : "StrategyRange")}] has {ValueDisplay.Format(limit)}, but BigInteger has only whole numbers.", ex);
        }
    }

    private static T ToNumber<T>(object limit, bool moveLimits)
        where T : INumberBase<T>, IMinMaxValue<T>
    {
        var attribute = moveLimits ? "Range" : "StrategyRange";
        try
        {
            return AttributeValue.ToNumber<T>(limit);
        }
        catch (Exception ex) when (ex is OverflowException || (ex is FormatException && limit is double))
        {
            return moveLimits && limit is not string
                ? limit is < 0L or < 0.0 ? T.MinValue : T.MaxValue
                : throw new ArgumentException($"[{attribute}] has {Convert.ToString(limit, CultureInfo.InvariantCulture)}, but {Describe<T>(limit)}.", ex);
        }
        catch (FormatException ex)
        {
            throw new ArgumentException($"[{attribute}] has \"{limit}\", which isn't a number.", ex);
        }
    }

    private static string Describe<T>(object limit)
        where T : INumberBase<T>, IMinMaxValue<T>
    {
        return double.TryParse(Convert.ToString(limit, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, out var number)
                && number >= double.CreateSaturating(T.MinValue) && number <= double.CreateSaturating(T.MaxValue) && !double.IsInteger(number)
            ? $"{TypeName.Of(typeof(T))} has only whole numbers"
            : string.Create(CultureInfo.InvariantCulture, $"{TypeName.Of(typeof(T))} goes from {Exact(T.MinValue)} to {Exact(T.MaxValue)}");

        // Half would show 65504 as 65500.
        static object Exact(T value)
        {
            return value is Half half ? (double)half : value;
        }
    }

    private static T Parse<T>(object limit)
        where T : IParsable<T>
    {
        return limit is string text
            ? AttributeValue.Parse<T>(text)
            : throw new ArgumentException($"[StrategyRange] needs text for {TypeName.Of(typeof(T))}, not {Convert.ToString(limit, CultureInfo.InvariantCulture)}.");
    }
}