// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Generic;

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class IdentifierStringStrategyTests
{
    // --- Behaviour 1: all generated values match [a-z]+\d+ ---

    [Fact]
    public void IdentifierStrings_AllValuesMatchPattern()
    {
        var strategy = Strategy.IdentifierStrings();
        Assert.All(strategy.WithSeed(42UL).Sample(200), value => Assert.Matches("^[a-z]+[0-9]+$", value));
    }

    // --- Behaviour 2: prefix length bounded by minPrefixLength/maxPrefixLength ---

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 4)]
    [InlineData(3, 3)]
    public void IdentifierStrings_PrefixLengthWithinBounds(int minPrefixLength, int maxPrefixLength)
    {
        var strategy = Strategy.IdentifierStrings(
            minPrefixLength: minPrefixLength,
            maxPrefixLength: maxPrefixLength,
            minDigits: 1,
            maxDigits: 1);

        Assert.All(strategy.WithSeed(77UL).Sample(100), value =>
        {
            var prefix = value[..^1];
            Assert.InRange(prefix.Length, minPrefixLength, maxPrefixLength);
        });
    }

    // --- Behaviour 3: digit count bounded by minDigits/maxDigits ---

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    [InlineData(4, 4)]
    public void IdentifierStrings_DigitCountWithinBounds(int minDigits, int maxDigits)
    {
        var strategy = Strategy.IdentifierStrings(
            minPrefixLength: 1,
            maxPrefixLength: 1,
            minDigits: minDigits,
            maxDigits: maxDigits);

        Assert.All(strategy.WithSeed(55UL).Sample(100), value =>
        {
            var digits = value[1..];
            Assert.InRange(digits.Length, minDigits, maxDigits);
        });
    }

    // --- Behaviour 4: replay with all-minimum draws produces "a0" ---

    [Fact]
    public void IdentifierStrings_AllMinimumReplay_ProducesA0()
    {
        // Minimum replay: prefix length = 1 ('a'), digit length = 1 ('0')
        // IR nodes order: StringLength(1,1,6), StringChar('a','a','z') x1,
        //                 StringLength(1,1,4), StringChar('0','0','9') x1
        IRNode[] nodes =
        [
            IRNode.ForStringLength(1UL, 1UL, 6UL),   // prefix length = 1
            IRNode.ForStringChar((ulong)'a', (ulong)'a', (ulong)'z'), // prefix[0] = 'a'
            IRNode.ForStringLength(1UL, 1UL, 4UL),   // digit length = 1
            IRNode.ForStringChar((ulong)'0', (ulong)'0', (ulong)'9'), // digit[0] = '0'
        ];

        var replay = ConjectureData.ForRecord(nodes);
        var strategy = Strategy.IdentifierStrings();
        var value = strategy.Generate(replay);

        Assert.Equal("a0", value);
    }
}
