// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.SelfTests;

/// <summary>Builds random strategies in which filters give up. No such strategy may fail a test, or give a value that a filter rejected.</summary>
public class RejectedValueSelfTests
{
    private const int Rejected = -1;

    private static readonly Strategy<int> Numbers = Strategy.Integers(0, 9);

    private sealed class NestedStrategies : IStrategyProvider<Strategy<int>>
    {
        public Strategy<Strategy<int>> Create()
        {
            return Strategy.Recursive(
                Strategy.ElementOf<Strategy<int>>(
                [
                    Numbers,
                    Numbers.Where(static _ => false),
                    Strategy.Booleans().SelectMany(static found => Numbers.Where(_ => found)),
                ]),
                static inner => Strategy.Tuples(inner, inner, Strategy.Integers(0, 8)).Select(static x => Combine(x.Item1, x.Item2, x.Item3)),
                maxDepth: 3);
        }

        private static Strategy<int> Combine(Strategy<int> first, Strategy<int> second, int kind)
        {
            return kind switch
            {
                0 => Strategy.Compose(c => c.Generate(first) + c.Generate(second)),
                1 => Strategy.Compose(c => OrElse(() => c.Generate(first), static () => Rejected)),
                2 => Strategy.Compose(c => OrElse(() => c.Generate(first), () => Rejected - c.Generate(Numbers))),
                3 => Strategy.Compose(c => OrElse(() => c.Generate(first), static () => throw new FormatException())),
                4 => Strategy.Compose(c =>
                    {
                        var value = c.Generate(first);
                        return OrElse(() => Assume(c, value), static () => Rejected) + c.Generate(second);
                    }),
                5 => Strategy.Tuples(first, second).Select(static pair => pair.Item1 + pair.Item2),
                6 => Strategy.Lists(first, maxSize: 3).Select(static list => list.Sum()),
                7 => first.SelectMany(_ => second),
                _ => Strategy.OneOf(first, second),
            };
        }

        private static int Assume(IGenerationContext context, int value)
        {
            context.Assume(value % 2 == 0);
            return value;
        }

        private static int OrElse(Func<int> generate, Func<int> other)
        {
            try
            {
                return generate();
            }
            catch (Exception)
            {
                return other();
            }
        }
    }

    [PropertyTest(MaxExamples = 300)]
    public void StrategyWithFiltersThatGiveUp_GivesAValueOrRejectsTheExample([From<NestedStrategies>] Strategy<int> strategy, ulong seed)
    {
        SplittableRandom random = new(seed);
        for (var i = 0; i < 10; i++)
        {
            var data = ConjectureData.ForGeneration(random.Split());
            try
            {
                var value = strategy.Generate(data);
                Assert.True(value >= 0, $"{value} was made from a rejected value.");
                Assert.Equal(Status.Valid, data.Status);
            }
            catch (UnsatisfiedAssumptionException)
            {
                Assert.Equal(Status.Invalid, data.Status);
                continue;
            }

            var replayed = 0;
            Assert.Equal(Status.Valid, SelfTestHelpers.Replay(data.IRNodes, replay => replayed = strategy.Generate(replay)));
            Assert.Equal(strategy.Generate(ConjectureData.ForRecord(data.IRNodes)), replayed);
        }
    }
}