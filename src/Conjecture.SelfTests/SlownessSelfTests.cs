// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

using Conjecture.Internal;

using Xunit;

namespace Conjecture.SelfTests;

/// <summary>Conjecture formats, compares and writes the values of its users, which can be large.</summary>
public class SlownessSelfTests
{
    [Fact]
    public async Task Quote_LongText_IsLinear()
    {
        await Property.ForAllSizes(Strategy.Chars(), static (char[] text) => TextEscaper.Quote(new string(text)), Growth.Linear);
    }

    [Fact]
    public async Task Format_LongList_IsLinear()
    {
        await Property.ForAllSizes(Strategy.Integers<int>(), static (int[] items) => ValueDisplay.Format(items), Growth.Linear);
    }

    [Fact]
    public async Task CSharpLiteral_LongList_IsLinear()
    {
        await Property.ForAllSizes(Strategy.Integers<int>(), static (int[] items) => new CSharpLiteral().Of(items, typeof(int[])), Growth.Linear);
    }

    [Fact]
    public async Task ValueDifference_LargeSet_IsLinear()
    {
        await Property.ForAllSizes(
            Strategy.Integers<int>(),
            static items => (items.ToHashSet(), items.Reverse().ToHashSet()),
            static sets => ValueDifference.Find(sets.Item1, sets.Item2),
            Growth.Linear);
    }

    [Fact]
    public async Task ValueDifference_LargeDictionary_IsLinear()
    {
        await Property.ForAllSizes(
            Strategy.Integers<int>(),
            static items => (ToDictionary(items), ToDictionary(items.Reverse())),
            static dictionaries => ValueDifference.Find(dictionaries.Item1, dictionaries.Item2),
            Growth.Linear);
    }

    [Fact]
    public async Task RegexParser_LongPattern_IsLinear()
    {
        await Property.ForAllSizes(
            Strategy.ElementOf(["ab", "(?:c|d)*", "(a)", "[a-z]+", "[a-z-[b]]", "x{2}", "(?#comment)", " "]),
            static (string[] parts) => RegexParser.Parse(string.Concat(parts), RegexOptions.None),
            Growth.Linear);
    }

    /// <summary>With lists, which are never equal to each other on their own.</summary>
    private static Dictionary<int, List<int>> ToDictionary(IEnumerable<int> keys)
    {
        return keys.Distinct().ToDictionary(static key => key, static key => new List<int> { key });
    }
}