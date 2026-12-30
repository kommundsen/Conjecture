// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class EnhancedCounterexampleFormatterTests
{
    [Fact]
    public void Format_IncludesExampleCount_InOutput()
    {
        var parameters = new[] { ("x", (object)1) };

        var result = CounterexampleFormatter.Format(parameters, seed: 0UL, exampleCount: 42, shrinkCount: 0);

        Assert.Contains("Falsifying example found after 42 examples", result);
    }

    [Fact]
    public void Format_IncludesShrinkCount_InOutput()
    {
        var parameters = new[] { ("x", (object)1) };

        var result = CounterexampleFormatter.Format(parameters, seed: 0UL, exampleCount: 1, shrinkCount: 5);

        Assert.Contains("(shrunk 5 times)", result);
    }

    [Fact]
    public void Format_ZeroShrinks_IncludesZeroShrinkLine()
    {
        var parameters = new[] { ("x", (object)1) };

        var result = CounterexampleFormatter.Format(parameters, seed: 0UL, exampleCount: 1, shrinkCount: 0);

        Assert.Contains("(shrunk 0 times)", result);
    }

    [Fact]
    public void Format_UsesFormatterRegistry_WhenRegistered()
    {
        FormatterRegistry.Register<FormattedValue>(new FormattedValueFormatter());
        var value = new FormattedValue(99);
        var parameters = new[] { ("v", (object)value) };

        var result = CounterexampleFormatter.Format(parameters, seed: 0UL, exampleCount: 1, shrinkCount: 0);

        FormatterRegistry.Register<FormattedValue>(null);
        Assert.Contains("v = FORMATTED(99)", result);
    }

    [Fact]
    public void Format_FallsBackToToString_WhenNoFormatterRegistered()
    {
        FormatterRegistry.Register<UnformattedValue>(null);
        var value = new UnformattedValue("hello");
        var parameters = new[] { ("v", (object)value) };

        var result = CounterexampleFormatter.Format(parameters, seed: 0UL, exampleCount: 1, shrinkCount: 0);

        Assert.Contains("v = hello", result);
    }

    [Fact]
    public void Format_IncludesSeedLine()
    {
        var parameters = new[] { ("x", (object)1) };

        var result = CounterexampleFormatter.Format(parameters, seed: 0xDEADBEEFUL, exampleCount: 1, shrinkCount: 0);

        Assert.Contains("Reproduce with: [PropertyTest(Seed = 0xDEADBEEF)]", result);
    }

    [Fact]
    public void Format_OneExample_UsesTheSingular()
    {
        Assert.Contains("after 1 example (shrunk 1 time)", CounterexampleFormatter.Format([("x", 1)], seed: 1, exampleCount: 1, shrinkCount: 1));
    }

    private sealed class FormattedValue(int n)
    {
        public int N => n;
    }

    private sealed class FormattedValueFormatter : IValueFormatter<FormattedValue>
    {
        public string Format(FormattedValue value)
        {
            return $"FORMATTED({value.N})";
        }
    }

    private sealed class UnformattedValue(string s)
    {
        public override string ToString()
        {
            return s;
        }
    }
}