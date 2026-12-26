// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;
using System.Text;

using Conjecture;

namespace Conjecture.Core.Tests.Strategies;

/// <summary>Every factory that takes a minimum and a maximum rejects them in the wrong order, when it is called.</summary>
public sealed class StrategyLimitTests
{
    private static readonly Strategy<int> Ints = Strategy.Integers<int>();
    private static readonly DateTime Day = new(2026, 1, 1);

    private static readonly Dictionary<string, Action> WrongOrder = new()
    {
        ["Integers"] = static () => Strategy.Integers(2, 1),
        ["Integers<BigInteger>"] = static () => Strategy.Integers(new BigInteger(2), new BigInteger(1)),
        ["Doubles"] = static () => Strategy.Doubles(2, 1),
        ["Floats"] = static () => Strategy.Floats(2, 1),
        ["Halves"] = static () => Strategy.Halves((Half)2, (Half)1),
        ["Decimals"] = static () => Strategy.Decimals(2, 1),
        ["Decimals with scale"] = static () => Strategy.Decimals(2, 1, 2),
        ["Arrays"] = static () => Strategy.Arrays(Ints, 2, 1),
        ["Lists"] = static () => Strategy.Lists(Ints, 2, 1),
        ["Sets"] = static () => Strategy.Sets(Ints, 2, 1),
        ["Dictionaries"] = static () => Strategy.Dictionaries(Ints, Ints, 2, 1),
        ["Strings, length"] = static () => Strategy.Strings(2, 1),
        ["Strings, length with alphabet"] = static () => Strategy.Strings(2, 1, alphabet: "a"),
        ["Strings, codepoints"] = static () => Strategy.Strings(minCodepoint: 2, maxCodepoint: 1),
        ["IdentifierStrings, prefix"] = static () => Strategy.IdentifierStrings(minPrefixLength: 2, maxPrefixLength: 1),
        ["IdentifierStrings, digits"] = static () => Strategy.IdentifierStrings(minDigits: 2, maxDigits: 1),
        ["NumericStrings"] = static () => Strategy.NumericStrings(2, 1),
        ["HostNameStrings"] = static () => Strategy.HostNameStrings(2, 1),
        ["Runes"] = static () => Strategy.Runes(new Rune('b'), new Rune('a')),
        ["DateTimes"] = static () => Strategy.DateTimes(Day.AddDays(1), Day),
        ["DateTimeOffsets"] = static () => Strategy.DateTimeOffsets(DateTimeOffset.MaxValue, DateTimeOffset.MinValue),
        ["DateOnlyValues"] = static () => Strategy.DateOnlyValues(DateOnly.MaxValue, DateOnly.MinValue),
        ["TimeOnlyValues"] = static () => Strategy.TimeOnlyValues(TimeOnly.MaxValue, TimeOnly.MinValue),
        ["TimeSpans"] = static () => Strategy.TimeSpans(TimeSpan.MaxValue, TimeSpan.MinValue),
    };

    private static readonly Dictionary<string, Action> OutOfRange = new()
    {
        ["Arrays"] = static () => Strategy.Arrays(Ints, -1, 1),
        ["Lists"] = static () => Strategy.Lists(Ints, -1, 1),
        ["Strings, length"] = static () => Strategy.Strings(-1, 1),
        ["Strings, first codepoint"] = static () => Strategy.Strings(minCodepoint: -1),
        ["Strings, last codepoint"] = static () => Strategy.Strings(maxCodepoint: 0x110000),
        ["VersionStrings, negative"] = static () => Strategy.VersionStrings(maxMajor: -1),
        ["VersionStrings, more than a digit"] = static () => Strategy.VersionStrings(maxPatch: 10),
    };

    public static TheoryData<string> WrongOrderNames => [.. WrongOrder.Keys];

    public static TheoryData<string> OutOfRangeNames => [.. OutOfRange.Keys];

    [Theory]
    [MemberData(nameof(WrongOrderNames))]
    public void Factory_MinimumAboveMaximum_Throws(string factory)
    {
        Assert.ThrowsAny<ArgumentException>(WrongOrder[factory]);
    }

    [Theory]
    [MemberData(nameof(OutOfRangeNames))]
    public void Factory_ImpossibleLimit_Throws(string factory)
    {
        Assert.ThrowsAny<ArgumentException>(OutOfRange[factory]);
    }

    [Fact]
    public void Lists_MinimumAboveMaximum_NamesBothLimits()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(static () => Strategy.Lists(Ints, 5, 3));

        Assert.Equal("minSize", ex.ParamName);
        Assert.Contains("minSize must be less than or equal to maxSize (3).", ex.Message);
    }
}