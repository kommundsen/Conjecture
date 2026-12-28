// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class CallChainStrategyTests
{
    private static readonly Strategy<CallChain<IEnumerable<int>, object?>> Queries = Strategy.CallChains<IEnumerable<int>, object?>(static calls => calls
        .Add(static (IEnumerable<int> q) => q.Distinct())
        .Add(static (IEnumerable<int> q, int n) => q.Skip(n), Strategy.Integers(0, 5))
        .Add(static (IEnumerable<int> q) => q.Order())
        .Add(static (IOrderedEnumerable<int> q) => q.ThenBy(static x => -x))
        .Add(static (IEnumerable<int> q) => q.Select(static x => x.ToString()))
        .Add(static (IEnumerable<string> q) => q.Distinct())
        .Add(static (IEnumerable<int> q) => q.Sum())
        .Add(static (IEnumerable<int> q) => q.Count())
        .Add(static (IEnumerable<string> q) => q.Count()));

    [Fact]
    public void Run_MakesTheCallsInOrder()
    {
        var chains = Strategy.CallChains<int, string>(
            static calls => calls
                .Add(static (int n, int x) => n + x, Strategy.Constant(2))
                .Add(static (int n) => $"{n}")
                .Add(static (string s, char a, char b) => s.Replace(a, b), Strategy.Constant('5'), Strategy.Constant('x')),
            minCalls: 3);

        Assert.All(chains.WithSeed(1).Sample(100), static chain =>
        {
            var additions = chain.ToString().Split(" + 2").Length - 1;
            var expected = $"{3 + (2 * additions)}";
            Assert.Equal(chain.ToString().Contains("Replace") ? expected.Replace('5', 'x') : expected, chain.Run(3));
        });
    }

    [Fact]
    public void Run_CanBeRepeated()
    {
        int[] numbers = [3, 1, 3, 2];

        Assert.All(Queries.WithSeed(1).Sample(100), chain =>
            Assert.Null(ValueDifference.Find(ValueDifference.ReadLazy(chain.Run(numbers)), ValueDifference.ReadLazy(chain.Run(numbers)))));
    }

    [Fact]
    public void Lengths_AreSpreadAlthoughSomeCallsEndTheChain()
    {
        var lengths = Queries.WithSeed(1).Sample(1100).Select(static chain => chain.Links.Count).CountBy(static length => length).ToDictionary();

        Assert.Equal(Enumerable.Range(0, 11), lengths.Keys.Order());
        Assert.All(lengths.Values, static count => Assert.InRange(count, 60, 140));
    }

    [Fact]
    public void Calls_FollowTheTypeBefore()
    {
        string[] texts = [.. Queries.WithSeed(1).Sample(1000).Select(static chain => chain.ToString())];

        Assert.All(texts.Where(static text => text.Contains("ThenBy")), static text => Assert.Matches(@"(Order\(\)|ThenBy\(x => -x\))\.ThenBy", text));
        Assert.Contains(texts, static text => text.Contains("Order().ThenBy(x => -x).Skip("));
        Assert.All(texts.Where(static text => text.Contains("Count()") || text.Contains("Sum()")), static text => Assert.Matches(@"(Count|Sum)\(\)$", text));
    }

    [Fact]
    public void Result_IsWhatTheLastCallReturns()
    {
        var chains = Strategy.CallChains<IEnumerable<int>, int>(
            static calls => calls
                .Add(static (IEnumerable<int> q) => q.Distinct())
                .Add(static (IEnumerable<int> q) => q.Count()),
            maxCalls: 4);
        var samples = chains.WithSeed(1).Sample(200);

        Assert.Equal([1, 2, 3, 4], samples.Select(static chain => chain.Links.Count).Distinct().Order());
        Assert.All(samples, static chain => Assert.InRange(chain.Run([1, 1, 2]), 2, 3));
    }

    [Fact]
    public void SomeLengthsAreImpossible_OthersAreUsed()
    {
        var chains = Strategy.CallChains<int, int>(
            static calls => calls
                .Add(static (int n) => $"{n}")
                .Add(static (string s) => s.Length),
            minCalls: 1,
            maxCalls: 5);

        Assert.Equal([2, 4], chains.WithSeed(1).Sample(100).Select(static chain => chain.Links.Count).Distinct().Order());
    }

    [Fact]
    public void Replay_MakesTheSameChain()
    {
        // What comes after the chain shows whether a replay is still in step.
        var strategy = Strategy.Tuples(Queries, Strategy.Integers<int>());
        for (var seed = 0UL; seed < 50; seed++)
        {
            var data = ConjectureData.ForGeneration(new SplittableRandom(seed));
            var (chain, number) = strategy.Generate(data);
            var (replayed, replayedNumber) = strategy.Generate(ConjectureData.ForRecord(data.IRNodes));

            Assert.Equal(chain.ToString(), replayed.ToString());
            Assert.Equal(number, replayedNumber);
        }
    }

    [Fact]
    public void ArgumentWithoutValue_RejectsTheExample()
    {
        var chains = Strategy.CallChains<int, int>(
            static calls => calls.Add(static (int n, int x) => n + x, Strategy.Integers(0, 9).Where(static x => x > 9)), minCalls: 1);
        var data = ConjectureData.ForGeneration(new SplittableRandom(1));

        Assert.Throws<UnsatisfiedAssumptionException>(() => chains.Generate(data));
        Assert.Equal(Status.Invalid, data.Status);
    }

    [Fact]
    public void NoSuchChain_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(static () => Strategy.CallChains<int, string>(
            static calls => calls.Add(static (int n) => n + 1)));

        Assert.Equal("configure", ex.ParamName);
        Assert.StartsWith("No chain of 0 to 10 calls starts with int and ends with string.", ex.Message);
    }

    [Fact]
    public void CallThatNoChainHas_Throws()
    {
        var wrongInput = Assert.Throws<ArgumentException>(static () => Strategy.CallChains<IEnumerable<int>, object?>(
            static calls => calls
                .Add((IEnumerable<int> q) => q.Distinct())
                .Add((List<int> list) => list.AsReadOnly())));
        var deadEnd = Assert.Throws<ArgumentException>(static () => Strategy.CallChains<int, int>(
            static calls => calls
                .Add((int n) => n + 1)
                .Add((int n) => $"{n}")));
        var tooShort = Assert.Throws<ArgumentException>(static () => Strategy.CallChains<int, object?>(
            static calls => calls
                .Add((int n) => $"{n}")
                .Add((string s) => s.Length),
            maxCalls: 1));

        Assert.StartsWith(
            "No chain can have \"(List<int> list) => list.AsReadOnly()\". A call needs one before it that returns List<int>, and at most 10 calls from IEnumerable<int> to object.",
            wrongInput.Message);
        Assert.Contains("\"(int n) => $\"{n}\"\"", deadEnd.Message);
        Assert.Contains("\"(string s) => s.Length\"", tooShort.Message);
    }

    [Fact]
    public void WrongArguments_ThrowAtOnce()
    {
        Assert.Throws<ArgumentNullException>(static () => Strategy.CallChains<int, int>(null!));
        Assert.Throws<ArgumentNullException>(static () => Strategy.CallChains<int, int>(static calls => calls.Add<int, int>(null!)));
        Assert.Throws<ArgumentNullException>(static () => Strategy.CallChains<int, int>(static calls => calls.Add(static (int n, int x) => n + x, null!)));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Strategy.CallChains<int, int>(static _ => { }, minCalls: -1));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Strategy.CallChains<int, int>(static _ => { }, maxCalls: 1001));
        Assert.ThrowsAny<ArgumentException>(static () => Strategy.CallChains<int, int>(static _ => { }, minCalls: 2, maxCalls: 1));
    }

    [Fact]
    public void LongestChain_Works()
    {
        var chains = Strategy.CallChains<int, int>(static calls => calls.Add(static (int n) => n + 1), minCalls: 1000, maxCalls: 1000);

        Assert.Equal(1000, chains.Sample().Run(0));
    }
}