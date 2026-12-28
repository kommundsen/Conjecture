// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Linq.Expressions;

namespace Conjecture.Core.Tests.EndToEnd;

/// <summary>Bugs that only some chains of calls find. The smallest failing chain has only the calls that matter.</summary>
public class CallChainE2ETests
{
    private static Strategy<CallChain<Numbers, object?>> Chains()
    {
        return Strategy.CallChains<Numbers, object?>(static calls => calls
            .Add(static (Numbers q) => q.Reverse())
            .Add(static (Numbers q, int n) => q.Skip(n), Strategy.Integers(0, 9))
            .Add(static (Numbers q, int n) => q.Add(n), Strategy.Integers(-9, 9))
            .Add(static (Numbers q) => q.ToTexts())
            .Add(static (Texts q) => q.Reverse())
            .Add(static (Texts q, int n) => q.Skip(n), Strategy.Integers(0, 9))
            .Add(static (Texts q) => q.ToNumbers())
            .Add(static (Numbers q) => q.Count())
            .Add(static (Texts q) => q.Count()));
    }

    [Theory]
    [InlineData("SkipAfterReverse", "value = start.Reverse().Skip(1)\n")]
    [InlineData("TextsToNumbers", "value = start.ToTexts().ToNumbers()\n")]
    [InlineData("AddTwice", "value = start.Add(0).Add(0)\n")]
    public async Task TwoCallsTogether_ShrinkToThem(string bug, string expected)
    {
        for (var seed = 1UL; seed <= 10; seed++)
        {
            var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllEqual(
                Chains(),
                static chain => Read(chain.Run(new([1, 2, 3], ""))),
                chain => Read(chain.Run(new([1, 2, 3], bug))),
                settings: new() { Seed = seed, MaxExamples = 1000, ExplainFailures = false }));

            Assert.Contains(expected, ex.Message.ReplaceLineEndings("\n"));
        }
    }

    [Fact]
    public async Task CallThatThrows_IsOneFailure()
    {
        // The exception comes from .NET, so only the lambdas of the chain and the test are code of the user.
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(static () => Property.ForAll(
            Strategy.CallChains<IEnumerable<int>, object?>(static calls => calls
                .Add(static (IEnumerable<int> q, int n) => q.Take(n), Strategy.Integers(0, 9))
                .Add(static (IEnumerable<int> q) => q.Distinct())
                .Add(static (IEnumerable<int> q) => q.Max())
                .Add(static (IEnumerable<int> q) => q.Min())
                .Add(static (IEnumerable<int> q) => q.First())),
            static chain => _ = chain.Run([1, 2, 3]),
            new() { Seed = 1, ExplainFailures = false, ReportMultipleBugs = true }));

        Assert.Contains("value = start.Take(0).", ex.Message);
        Assert.DoesNotContain("different failures", ex.Message);
    }

    [Fact]
    public async Task CompiledExpressionThatThrows_ShrinksFully()
    {
        // Each one is compiled to a method with another name, as EF Core does for each query.
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(static () => Property.ForAll(
            Strategy.Lists(Strategy.Integers(0, 9), 0, 9),
            static list =>
            {
                Expression<Func<int, int>> divide = x => 10 / x;
                var compiled = divide.Compile();
                list.ForEach(x => compiled(x));
            },
            new() { Seed = 1, ExplainFailures = false, ReportMultipleBugs = true }));

        Assert.Contains("value = [0]", ex.Message);
        Assert.DoesNotContain("different failures", ex.Message);
    }

    private static object? Read(object? result)
    {
        return result switch { Numbers numbers => numbers.Items, Texts texts => texts.Items, _ => result };
    }

    /// <summary>A fluent API with a bug.</summary>
    private sealed record Numbers(int[] Items, string Bug, string LastCall = "")
    {
        internal Numbers Reverse()
        {
            return With([.. Items.Reverse()], nameof(Reverse));
        }

        internal Numbers Skip(int n)
        {
            return With([.. Items.Skip(Bug == "SkipAfterReverse" && LastCall == nameof(Reverse) ? n - 1 : n)], nameof(Skip));
        }

        internal Numbers Add(int n)
        {
            return With([.. Items.Select(x => x + n + (Bug == "AddTwice" && LastCall == nameof(Add) ? 1 : 0))], nameof(Add));
        }

        internal Texts ToTexts()
        {
            return new([.. Items.Select(static x => $"{x}")], Bug);
        }

        internal int Count()
        {
            return Items.Length;
        }

        private Numbers With(int[] items, string call)
        {
            return new(items, Bug, call);
        }
    }

    private sealed record Texts(string[] Items, string Bug)
    {
        internal Texts Reverse()
        {
            return this with { Items = [.. Items.Reverse()] };
        }

        internal Texts Skip(int n)
        {
            return this with { Items = [.. Items.Skip(n)] };
        }

        internal Numbers ToNumbers()
        {
            return new([.. Items.Skip(Bug == "TextsToNumbers" ? 1 : 0).Select(int.Parse)], Bug);
        }

        internal int Count()
        {
            return Items.Length;
        }
    }
}