// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests.Formatting;

public class ValueFormatterTests
{
    private sealed class IntLiteralFormatter : IValueFormatter<int>
    {
        public string Format(int value)
        {
            return value.ToString();
        }
    }

    private sealed class TaggedFormatter : IValueFormatter<int>
    {
        public string Format(int value)
        {
            return $"<{value}>";
        }
    }

    [Fact]
    public void Format_PositiveInt_ReturnsExpectedString()
    {
        IValueFormatter<int> formatter = new IntLiteralFormatter();

        var result = formatter.Format(42);

        Assert.Equal("42", result);
    }

    [Fact]
    public void Format_NegativeInt_ReturnsExpectedString()
    {
        IValueFormatter<int> formatter = new IntLiteralFormatter();

        var result = formatter.Format(-7);

        Assert.Equal("-7", result);
    }

    [Fact]
    public void Format_Zero_ReturnsExpectedString()
    {
        IValueFormatter<int> formatter = new IntLiteralFormatter();

        var result = formatter.Format(0);

        Assert.Equal("0", result);
    }

    [PropertyTest]
    [Example(1)]
    [Example(42)]
    [Example(-3)]
    public void Format_WithTaggedFormatter_WrapsValueInAngledBrackets(int value)
    {
        IValueFormatter<int> formatter = new TaggedFormatter();

        var result = formatter.Format(value);

        Assert.Equal($"<{value}>", result);
    }

    [Fact]
    public void Format_ReceivesExactValuePassed()
    {
        var formatter = new CapturingFormatter();

        formatter.Format(99);

        Assert.Equal(99, formatter.LastValue);
    }

    private sealed class CapturingFormatter : IValueFormatter<int>
    {
        public int LastValue { get; private set; }
        public string Format(int value) { LastValue = value; return value.ToString(); }
    }
}