// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Interactive;

namespace Conjecture.Core.Tests.Interactive;

public class StrategyExtensionsInteractivePreviewTests
{
    // --- Preview ---

    [Fact]
    public void Preview_DefaultCount_Returns20Values()
    {
        var strategy = Strategy.Integers<int>(1, 1000);

        var text = strategy.Preview();

        // 20 values separated by ", " means 19 commas.
        var commaCount = CountOccurrences(text, ", ");
        Assert.Equal(19, commaCount);
    }

    [Fact]
    public void Preview_CountAbove100_IsCappedAt100()
    {
        var strategy = Strategy.Integers<int>(1, 1000);

        var text = strategy.Preview(150);

        // 100 values = 99 ", " separators on the first line.
        var valuesLine = text.Split('\n')[0];
        var commaCount = CountOccurrences(valuesLine, ", ");
        Assert.Equal(99, commaCount);
    }

    [Fact]
    public void Preview_CountAbove100_IncludesTruncationNotice()
    {
        var strategy = Strategy.Integers<int>(1, 1000);

        var text = strategy.Preview(150);

        Assert.Contains("capped", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("100", text);
    }

    [Fact]
    public void Preview_SameSeedTwice_ProducesIdenticalOutput()
    {
        var strategy = Strategy.Integers<int>(1, 1000);

        var first = strategy.Preview(seed: 42UL);
        var second = strategy.Preview(seed: 42UL);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Preview_ReturnsCommaSeparatedValues()
    {
        var strategy = Strategy.Constant(7);

        var text = strategy.Preview();

        Assert.Contains("7", text);
        Assert.Contains(", ", text);
    }

    // --- SampleTable ---

    [Fact]
    public void SampleTable_DefaultCount_Returns10Values()
    {
        var strategy = Strategy.Integers<int>(1, 1000);

        var text = strategy.SampleTable();

        // Header line + separator line + 10 data lines = 12 lines total.
        var lines = text.Split('\n');
        Assert.Equal(12, lines.Length);
    }

    [Fact]
    public void SampleTable_CountAbove50_IsCappedAt50()
    {
        var strategy = Strategy.Integers<int>(1, 1000);

        var text = strategy.SampleTable(60);

        // Header + separator + 50 data lines + capped notice = 53 lines.
        var lines = text.Split('\n');
        Assert.Equal(53, lines.Length);
    }

    [Fact]
    public void SampleTable_ContainsTableHeaderAndSeparator()
    {
        var strategy = Strategy.Constant(99);

        var text = strategy.SampleTable();

        Assert.Contains("│", text);
        Assert.Contains("─", text);
        Assert.Contains("#", text);
        Assert.Contains("Value", text);
    }

    // --- helpers ---

    private static int CountOccurrences(string source, string token)
    {
        var count = 0;
        var index = 0;
        while ((index = source.IndexOf(token, index, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            count++;
            index += token.Length;
        }

        return count;
    }
}