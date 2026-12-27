// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class TextEscaperTests
{
    [Theory]
    [InlineData("a b", "a b")]
    [InlineData("a\"b'\\", @"a\""b'\\")]
    [InlineData("\0\r\n\t", @"\0\r\n\t")]
    [InlineData("\u001B\u007F\u0085", @"\u001B\u007F\u0085")]
    [InlineData("\u00A0\u200B\u202E\u2028\uFEFF", @"\u00A0\u200B\u202E\u2028\uFEFF")]
    [InlineData("\uE000\uFFFF", @"\uE000\uFFFF")]
    [InlineData("æ中😀", "æ中😀")]
    [InlineData("\U0010FFFF", @"\U0010FFFF")]
    [InlineData("e\u0301", "e\u0301")]
    [InlineData("\u0301\0\u0301", @"\u0301\0\u0301")]
    public void Escape_ShowsWhatCannotBeSeen(string text, string expected)
    {
        Assert.Equal(expected, TextEscaper.Escape(text, '"'));
    }

    [Fact]
    public void Escape_HalfOfAPair_IsEscaped()
    {
        Assert.Equal(@"\uD83Da\uDE00", TextEscaper.Escape("\uD83Da\uDE00", '"'));
    }

    [Fact]
    public void Quote_LongRunOfACharacter_IsShort()
    {
        Assert.Equal("new string('a', 5000)", TextEscaper.Quote(new('a', 5000)));
        Assert.Equal("\"x\" + new string('\\'', 50) + \"y\" + new string('\\0', 60)", TextEscaper.Quote("x" + new string('\'', 50) + "y" + new string('\0', 60)));
        Assert.Equal($"\"{new string('a', 49)}\"", TextEscaper.Quote(new('a', 49)));
        Assert.Equal("\"\"", TextEscaper.Quote(""));
    }

    [Fact]
    public void Format_Char_IsEscaped()
    {
        Assert.Equal(@"'\0'", ValueDisplay.Format('\0'));
        Assert.Equal(@"'\''", ValueDisplay.Format('\''));
        Assert.Equal("'\"'", ValueDisplay.Format('"'));
        Assert.Equal(@"'\uD800'", ValueDisplay.Format('\uD800'));
    }
}