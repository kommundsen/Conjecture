// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class ChainWriterTests
{
    private static readonly Strategy<int> Three = Strategy.Constant(3);

    [Fact]
    public void CallsOnTheResult_FollowEachOther()
    {
        Assert.Equal("start", Write<string>(static _ => { }));
        Assert.Equal(
            "start.Trim().PadLeft(3).Replace(\"a\", \"\\n\")",
            Write<string>(static calls => calls
                .Add(static (string s) => s.Trim())
                .Add(static (string s, int n) => s.PadLeft(n), Three)
                .Add(static (string s, string a, string b) => s.Replace(a, b), Strategy.Constant("a"), Strategy.Constant("\n"))));
    }

    [Fact]
    public void Operators_GetBracketsWhenNeeded()
    {
        Assert.Equal(
            "Math.Abs((start + 3) * 3).ToString().Length",
            Write<int>(static calls => calls
                .Add(static (int n, int x) => n + x, Three)
                .Add(static (int n, int x) => n * x, Three)
                .Add(static (int n) => Math.Abs(n))
                .Add(static (int n) => n.ToString())
                .Add(static (string s) => s.Length)));
    }

    [Fact]
    public void NegativeNumber_IsNoOtherOperator()
    {
        Assert.Equal(
            "Math.Max((-3).CompareTo(start), -(-3)) - -3",
            Write<int>(static calls => calls
                .Add(static (int n, int x) => Math.Max(x.CompareTo(n), -x), Strategy.Constant(-3))
                .Add(static (int n, int x) => n - x, Strategy.Constant(-3))));
    }

    [Fact]
    public void ResultThatIsUsedTwice_GetsAName()
    {
        Assert.Equal(
            "step1 = start.Skip(3); step2 = step1.Concat(step1).Skip(3); step2.Union(step2)",
            Write<IEnumerable<int>>(static calls => calls
                .Add(static (IEnumerable<int> q, int n) => q.Skip(n), Three)
                .Add(static (IEnumerable<int> q) => q.Concat(q))
                .Add(static (IEnumerable<int> q, int n) => q.Skip(n), Three)
                .Add(static (IEnumerable<int> q) => q.Union(q))));
        Assert.Equal("start.Union(start)", Write<IEnumerable<int>>(static calls => calls.Add(static (IEnumerable<int> q) => q.Union(q))));
    }

    [Fact]
    public void Statements_GetAName()
    {
        Assert.Equal(
            "step1 = { start.Add(3); return start; }; step1.Count",
            Write<List<int>>(static calls => calls
                .Add(
                    static (List<int> list, int n) =>
                    {
                        // A comment.
                        list.Add(n);
                        return list;
                    },
                    Three)
                .Add(static (List<int> list) => list.Count)));
    }

    [Fact]
    public void ChainInAChain_IsWrittenOut()
    {
        var inner = Strategy.CallChains<IEnumerable<int>, IEnumerable<int>>(
            static calls => calls.Add(static (IEnumerable<int> x) => x.Reverse()), minCalls: 2, maxCalls: 2);

        Assert.Equal(
            "step1 = start.Skip(3); step1.Union(step1.Take(1).Reverse().Reverse())",
            Write<IEnumerable<int>>(calls => calls
                .Add(static (IEnumerable<int> q, int n) => q.Skip(n), Three)
                .Add(static (IEnumerable<int> q, CallChain<IEnumerable<int>, IEnumerable<int>> other) => q.Union(other.Run(q.Take(1))), inner)));
    }

    [Fact]
    public void OnlyParametersAreReplaced()
    {
        Assert.Equal(
            "start.Select(x => new { n = x, Text = \"n q\", x.Length, C = 'n' }).Skip(3).Take(3 == 2 ? 3 : 0)",
            Write<IEnumerable<string>>(static calls => calls.Add(
                static (IEnumerable<string> q, int n) => q.Select(static x => new { n = x, Text = "n q", x.Length, C = 'n' }).Skip(n).Take(n == 2 ? n : 0),
                Three)));
        Assert.Equal("start[..3]", Write<string>(static calls => calls.Add(static (string s, int n) => s[..n], Three)));
        Assert.Equal("start.PadLeft(totalWidth: 3)", Write<string>(static calls => calls.Add(static (string s, int totalWidth) => s.PadLeft(totalWidth: totalWidth), Three)));
    }

    [Fact]
    public void Texts_AreReadAsCSharp()
    {
        Assert.Equal(
            "$\"{{n}} {3:00} \\\" {start}\" + @\"n \"\" n\\\" + 3",
            Write<string>(static calls => calls.Add(static (string s, int n) => $"{{n}} {n:00} \" {s}" + @"n "" n\" + n, Three)));
    }

    [Fact]
    public void ArgumentThatTheCodeDoesNotName_IsShownBehindIt()
    {
        Assert.Equal(
            "start + $\"\"\"{n}\"\"\" /* n = 3 */",
            Write<string>(static calls => calls.Add(static (string s, int n) => s + $"""{n}""", Three)));
    }

    [Fact]
    public void LineBreaksAndComments_AreLeftOut()
    {
        Assert.Equal(
            "start.Trim().PadLeft(3, 'x')",
            Write<string>(static calls => calls.Add(
                static (string s, int n) => s
                    .Trim() // Not needed.
                    .PadLeft(
                        n,
                        'x'),
                Three)));
    }

    [Fact]
    public void Method_IsWrittenAsACall()
    {
        Assert.Equal("Add(start, 3)", Write<int>(static calls => calls.Add<int, int, int>(Add, Three)));
        Assert.Equal("sum of start and 3", Write<int>(static calls => calls.Add(static (int n, int x) => n + x, Three, "(n, x) => sum of n and x")));
        Assert.Equal("call(start)", Write<int>(static calls => calls.Add(static (int n) => n, "")));
    }

    [Theory]
    [InlineData("q => q.Foo(\"abc")]
    [InlineData("q => $\"{q")]
    [InlineData("q => q /* never ends")]
    [InlineData("q => '\\")]
    [InlineData("q => $\"\"\"\"")]
    [InlineData("=>")]
    [InlineData("q => )))q")]
    [InlineData("@")]
    public void BrokenCode_IsStillShown(string expression)
    {
        Assert.NotEmpty(Write<int>(calls => calls.Add(static (int q) => q, expression)));
    }

    private static int Add(int a, int b)
    {
        return a + b;
    }

    /// <summary>Writes a chain with each call once, in this order.</summary>
    private static string Write<TStart>(Action<CallChainConfiguration> configure)
    {
        CallChainConfiguration configuration = new();
        configure(configuration);
        var data = ConjectureData.ForGeneration(new SplittableRandom(1));
        ChainWriter writer = new("start");
        writer.Write([.. configuration.Calls.Select(call => new ChainLink(call.Text, call.Bind(data)))]);
        return writer.ToString();
    }
}