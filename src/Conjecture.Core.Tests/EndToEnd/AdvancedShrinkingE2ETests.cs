// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.EndToEnd;

public class AdvancedShrinkingE2ETests
{
    // ── Float > 100.0 shrinks to smallest double above 100.0 ──────────────────

    [Fact]
    public async Task Float_GreaterThan100_ShrinksToSmallestDoubleAbove100()
    {
        ConjectureSettings settings = new() { MaxExamples = 200, Seed = 1UL, UseDatabase = false };

        var result = await TestRunner.Run(settings, data =>
        {
            var raw = data.NextFloat64(0UL, ulong.MaxValue);
            var x = Unsafe.BitCast<ulong, double>(raw);
            if (x > 100.0)
            {
                throw new Exception("too large");
            }
        });

        Assert.False(result.Passed);
        var shrunkBits = result.Counterexample![0].Value;
        var shrunkValue = Unsafe.BitCast<ulong, double>(shrunkBits);

        Assert.True(shrunkValue > 100.0, $"Shrunk value {shrunkValue} must be > 100.0");
        Assert.False(double.IsNaN(shrunkValue), "Shrunk value must not be NaN");
        Assert.False(double.IsInfinity(shrunkValue), "Shrunk value must not be infinite");
        Assert.Equal(Math.BitIncrement(100.0), shrunkValue);
    }

    // ── String containing "err" shrinks to exactly "err" ─────────────────────

    [Fact]
    public async Task String_ContainsErr_ShrinksToExactlyErr()
    {
        var strategy = Strategy.Strings(alphabet: "er");
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 2UL, UseDatabase = false };

        var result = await TestRunner.Run(settings, data =>
        {
            var s = strategy.Generate(data);
            if (s.Contains("err", StringComparison.Ordinal))
            {
                throw new Exception("contains err");
            }
        });

        Assert.False(result.Passed);
        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunk = strategy.Generate(replay);

        Assert.Equal("err", shrunk);
    }

    // ── List with sum > 100 shrinks to minimal single-element list ────────────

    [Fact]
    public async Task List_SumGreaterThan100_ShrinksToSingleElementList()
    {
        var strategy = Strategy.Lists(Strategy.Integers<int>(0, 200));
        ConjectureSettings settings = new() { MaxExamples = 200, Seed = 3UL, UseDatabase = false };

        var result = await TestRunner.Run(settings, data =>
        {
            var xs = strategy.Generate(data);
            if (xs.Sum() > 100)
            {
                throw new Exception("sum too large");
            }
        });

        Assert.False(result.Passed);
        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunk = strategy.Generate(replay);

        var single = Assert.Single(shrunk);
        Assert.Equal(101, single);
    }

    // ── Two-param sum > 100 shrinks to lex-minimal pair (0, 101) ─────────────

    [Fact]
    public async Task TwoParams_SumGreaterThan100_ShrinksToLexMinimalPair()
    {
        ConjectureSettings settings = new() { MaxExamples = 200, Seed = 4UL, UseDatabase = false };

        var result = await TestRunner.Run(settings, data =>
        {
            var a = data.NextInteger(0, 200);
            var b = data.NextInteger(0, 200);
            if (a + b > 100)
            {
                throw new Exception("sum too large");
            }
        });

        Assert.False(result.Passed);
        Assert.Equal(2, result.Counterexample!.Count);
        var shrunkA = result.Counterexample[0].Value;
        var shrunkB = result.Counterexample[1].Value;
        Assert.True(shrunkA + shrunkB > 100, $"Sum {shrunkA + shrunkB} must still be > 100");
        Assert.Equal(0UL, shrunkA);
        Assert.Equal(101UL, shrunkB);
    }

    // ── Deadline setting does not prevent correct shrinking ──────────────────

    [Fact]
    public async Task WithDeadline_PropertyFails_StillShrinksToMinimal()
    {
        ConjectureSettings settings = new()
        {
            MaxExamples = 200,
            Seed = 5UL,
            Deadline = TimeSpan.FromSeconds(30),
            UseDatabase = false,
        };

        var result = await TestRunner.Run(settings, data =>
        {
            var v = data.NextInteger(0, 10000);
            if (v >= 42)
            {
                throw new Exception("too large");
            }
        });

        Assert.False(result.Passed);
        Assert.Equal(42UL, result.Counterexample![0].Value);
    }
}