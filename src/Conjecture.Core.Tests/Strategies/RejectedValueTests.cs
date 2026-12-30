// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

/// <summary>A strategy that finds no value ends the example. It is no failure of the test, whatever the code around it does.</summary>
public class RejectedValueTests
{
    private static readonly Strategy<int> Never = Strategy.Integers(0, 9).Where(static _ => false);

    /// <summary>Finds no value in half of the examples.</summary>
    private static readonly Strategy<int> Sometimes = Strategy.Booleans().SelectMany(static found => Strategy.Integers(0, 9).Where(_ => found));

    private static readonly ConjectureSettings Settings = new() { MaxExamples = 50, Seed = 1UL };

    public static TheoryData<string, Strategy<int>> StrategiesThatGiveUp => new()
    {
        { "one draw", Strategy.Compose(static c => c.Generate(Sometimes)) },
        { "a draw after it", Strategy.Compose(static c => c.Generate(Sometimes) + c.Generate(Strategy.Integers(0, 9))) },
        { "nested", Strategy.Compose(static c => c.Generate(Strategy.Compose(static inner => inner.Generate(Sometimes)))) },
        { "with an assumption", Strategy.Compose(static c =>
            {
                var value = c.Generate(Sometimes);
                c.Assume(value > 3);
                return value;
            }) },
        { "caught, and another draw", Strategy.Compose(static c =>
            {
                try
                {
                    return c.Generate(Sometimes);
                }
                catch (Exception)
                {
                    return c.Generate(Strategy.Integers(-9, -1));
                }
            }) },
        { "caught, and no other draw", Strategy.Compose(static c =>
            {
                try
                {
                    return c.Generate(Sometimes);
                }
                catch (Exception)
                {
                    return -1;
                }
            }) },
        { "wrapped", Strategy.Compose(static c =>
            {
                try
                {
                    return c.Generate(Sometimes);
                }
                catch (Exception ex)
                {
                    throw new FormatException("wrapped", ex);
                }
            }) },
        { "in a task", Strategy.Compose(static c => Task.Run(() => c.Generate(Sometimes)).Result) },
        { "in a recursive list", Strategy.Recursive(
            Strategy.Compose(static c => c.Generate(Sometimes)),
            static inner => Strategy.Compose(c => c.Generate(Strategy.Lists(inner, maxSize: 3)).Sum())) },
        { "linked data", Strategy.Compose(static c => c.Generate(Strategy.ListsLinkedTo([1, 2], static _ => Sometimes, maxSize: 3)).Sum()) },
        { "a set", Strategy.Compose(static c => c.Generate(Strategy.Sets(Strategy.Integers(0, 1), minSize: c.Generate(Strategy.Integers(1, 3)), maxSize: 3)).Count) },
    };

    [Theory]
    [MemberData(nameof(StrategiesThatGiveUp), DisableDiscoveryEnumeration = true)]
    public async Task Compose_StrategyGivesUp_SkipsTheExample(string name, Strategy<int> strategy)
    {
        var count = 0;

        await Property.ForAll(strategy, value =>
        {
            count++;
            Assert.True(value >= 0, name);
        }, Settings);

        Assert.Equal(Settings.MaxExamples, count);
    }

    [Fact]
    public async Task Compose_StrategyNeverFindsAValue_SaysWhy()
    {
        var strategy = Strategy.Compose(static c =>
        {
            c.Generate(Never);
            return c.Generate(Strategy.Integers(0, 9));
        });

        var ex = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(strategy, static _ => { }, Settings));

        Assert.Contains("Where() rejected too many values", ex.Message);
    }

    [Fact]
    public void Compose_StrategyGivesUp_DoesNotRunAgain()
    {
        var count = 0;
        var strategy = Strategy.Compose(c =>
        {
            count++;
            return c.Generate(Never);
        });

        Assert.Throws<UnsatisfiedAssumptionException>(() => strategy.Generate(ConjectureData.ForGeneration(new SplittableRandom(1))));

        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Compose_CaughtAssumption_TriesAgain(bool wraps)
    {
        var strategy = Strategy.Compose(c =>
        {
            var value = c.Generate(Strategy.Integers(0, 9));
            try
            {
                c.Assume(value > 3);
                return value;
            }
            catch (Exception ex)
            {
                return wraps ? throw new FormatException("wrapped", ex) : -1;
            }
        });

        Assert.All(strategy.WithSeed(1).Sample(100), static value => Assert.InRange(value, 4, 9));
    }

    [Fact]
    public async Task Compose_ThrowsOnItsOwn_StillFails()
    {
        var strategy = Strategy.Compose<int>(static c => throw new FormatException($"{c.Generate(Strategy.Integers(0, 9))}"));

        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(strategy, static _ => { }, Settings));

        Assert.IsType<FormatException>(ex.InnerException);
    }

    [Fact]
    public async Task StateMachine_CommandGivesUp_SkipsTheExample()
    {
        await Property.ForAll(Strategy.StateMachineRuns(new Counter(), maxSteps: 4), static _ => { }, Settings);
    }

    [Fact]
    public async Task StateMachineAsync_CommandGivesUp_SkipsTheExample()
    {
        await Property.ForAll(new CounterAsync(), maxSteps: 4, Settings);
    }

    [Fact]
    public async Task ForAllParallel_CommandGivesUp_SkipsTheExample()
    {
        await Property.ForAllParallel(
            static () => new object(), Strategy.Compose(static c => c.Generate(Sometimes)), static (_, command) => command, maxSteps: 3, Settings with { MaxExamples = 5 });
    }

    [Fact]
    public async Task ForAllEqual_StrategyGivesUp_SkipsTheExample()
    {
        await Property.ForAllEqual(Strategy.Compose(static c => c.Generate(Sometimes)), static x => x, static x => x, settings: Settings);
    }

    [Fact]
    public async Task ForAllFaults_StrategyGivesUp_SkipsTheExample()
    {
        await Property.ForAll(
            Strategy.Compose(static c => c.Generate(Sometimes)),
            static _ => Property.ForAllFaults(static faults => { faults.Run(() => faults.Point("save")); }),
            Settings);
    }

    [Fact]
    public async Task ForAllSizes_StrategyGivesUp_TakesAnotherItem()
    {
        // Seldom, because giving up is slow, and this needs many items.
        var mostly = Strategy.Integers(0, 999).SelectMany(static x => Strategy.Integers(0, 9).Where(_ => x > 0));
        var count = 0;

        await Property.ForAllSizes(
            Strategy.Compose(c => c.Generate(mostly)),
            (int[] items) => { count = Math.Max(count, items.Length); },
            options: new() { Seed = 1UL });

        Assert.True(count > 0);
    }

    [Fact]
    public async Task ForAllSizes_StrategyNeverFindsAValue_SaysWhy()
    {
        var ex = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAllSizes(Never, static (int[] _) => { }));

        Assert.Contains("Where() rejected too many values", ex.Message);
    }

    [Fact]
    public async Task NotMatching_PatternMatchesEverything_SaysWhy()
    {
        var ex = await Assert.ThrowsAsync<ConjectureException>(
            () => Property.ForAll(Strategy.NotMatching(@"^[\s\S]*$"), static _ => { }, Settings with { MaxExamples = 1 }));

        Assert.Contains("doesn't match the pattern", ex.Message);
    }

    [Fact]
    public async Task ReDoSStrings_ValueAfterASlowOne_IsGenerated()
    {
        await Property.ForAll(
            Strategy.Tuples(Strategy.ReDoSStrings("^(a+)+$", maxMatchMilliseconds: 1), Strategy.Integers(0, 9)), static _ => { }, Settings);
    }

    private sealed class Counter : IStateMachine<int, int>
    {
        public int InitialState()
        {
            return 0;
        }

        public IEnumerable<Strategy<int>> Commands(int state)
        {
            return [Strategy.Compose(static c => c.Generate(Sometimes))];
        }

        public int RunCommand(int state, int command)
        {
            return state + command;
        }

        public void Invariant(int state)
        {
            Assert.True(state >= 0);
        }
    }

    private sealed class CounterAsync : IStateMachineAsync<int, int>
    {
        public ValueTask<int> InitialState(CancellationToken cancellationToken)
        {
            return new(0);
        }

        public IEnumerable<Strategy<int>> Commands(int state)
        {
            return [Strategy.Compose(static c => c.Generate(Sometimes))];
        }

        public ValueTask<int> RunCommand(int state, int command, CancellationToken cancellationToken)
        {
            return new(state + command);
        }

        public ValueTask Invariant(int state, CancellationToken cancellationToken)
        {
            return default;
        }
    }
}