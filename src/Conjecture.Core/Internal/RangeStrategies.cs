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
    internal static IGeneratableStrategy? For(Type type, object min, object max)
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
            _ when type == typeof(Half) => Strategy.Halves(AttributeValue.ToNumber<Half>(min), AttributeValue.ToNumber<Half>(max)),
            _ when type == typeof(float) => Strategy.Floats(AttributeValue.ToNumber<float>(min), AttributeValue.ToNumber<float>(max)),
            _ when type == typeof(double) => Strategy.Doubles(AttributeValue.ToNumber<double>(min), AttributeValue.ToNumber<double>(max)),
            _ when type == typeof(decimal) => Strategy.Decimals(AttributeValue.ToNumber<decimal>(min), AttributeValue.ToNumber<decimal>(max)),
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
            return Strategy.Integers(ToInteger<T>(min, Math.Ceiling), ToInteger<T>(max, Math.Floor));
        }
    }

    // A limit that the type doesn't have, such as 300 for a byte, leaves out nothing.
    private static T ToInteger<T>(object limit, Func<double, double> round)
        where T : IBinaryInteger<T>, IMinMaxValue<T>
    {
        return limit switch
        {
            long number => T.CreateSaturating(number),
            ulong number => T.CreateSaturating(number),
            double number => T.CreateSaturating(round(number)),
            _ => AttributeValue.ToNumber<T>(limit),
        };
    }

    private static T Parse<T>(object limit)
        where T : IParsable<T>
    {
        return limit is string text
            ? AttributeValue.Parse<T>(text)
            : throw new ArgumentException($"[StrategyRange] needs text for {TypeName.Of(typeof(T))}, not {Convert.ToString(limit, CultureInfo.InvariantCulture)}.");
    }
}