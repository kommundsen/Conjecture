// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class GrowthCheckTests
{
    private static long sink;

    [Fact]
    public void Sort_IsNotQuadratic()
    {
        var result = new GrowthCheck<int>(Strategy.Integers<int>(), Array.Sort, seed: 1).Run();

        Assert.False(result.IsExplosive);
        Assert.InRange(result.TimePower, 0, 1.5);
    }

    [Fact]
    public void SearchInALoop_IsQuadratic()
    {
        var result = new GrowthCheck<int>(Strategy.Integers<int>(), CountUnique, seed: 1).Run();

        Assert.InRange(result.TimePower, 1.5, 2.6);
    }

    [Fact]
    public void NestedRepeats_InARegex_Explode()
    {
        Regex regex = new("^(a+)+$", RegexOptions.Compiled);
        var characters = Strategy.Integers<int>(' ', '~').Select(c => (char)c);

        Assert.True(new GrowthCheck<char>(characters, text => sink += regex.IsMatch(new(text)) ? 1 : 0, seed: 1, 'a').Run().IsExplosive);
    }

    private static void CountUnique(int[] items)
    {
        List<int> unique = [];
        foreach (var item in items)
        {
            if (!unique.Contains(item))
            {
                unique.Add(item);
            }
        }

        sink += unique.Count;
    }
}