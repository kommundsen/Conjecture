// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests.Internal.Shrinker;

public class LowerCountPassTests
{
    [Fact]
    public async Task ValuesInALoop_BeforeTheOneThatFails()
    {
        await ReachesSize(1, Strategy.Compose(static ctx =>
        {
            var size = ctx.Generate(Strategy.Integers(1, 20));
            for (var i = 0; i < size; i++)
            {
                ctx.Generate(Strategy.Integers(0, 9));
                ctx.Generate(Strategy.Strings());
            }

            return new Draw(size, ctx.Generate(Strategy.Booleans()));
        }));
    }

    [Fact]
    public async Task EndDependsOnTheNumberToo()
    {
        await ReachesSize(2, Strategy.Compose(static ctx =>
        {
            var size = ctx.Generate(Strategy.Integers(1, 5));
            ctx.Generate(Strategy.Permutations([.. Enumerable.Range(0, size)]));
            var filled = ctx.Generate(Strategy.OneOf(Strategy.Constant(size), Strategy.Integers(0, size)));
            return new Draw(size, filled > 0 && filled < size);
        }));
    }

    private static async Task ReachesSize(int smallest, Strategy<Draw> strategy)
    {
        for (ulong seed = 1; seed <= 25; seed++)
        {
            var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                strategy,
                static draw =>
                {
                    if (draw.Fails)
                    {
                        throw new FormatException();
                    }
                },
                new() { Seed = seed, SaveExamples = false, ExplainFailures = false },
                TestContext.Current.CancellationToken));

            Assert.True(ex.Message.Contains($"Size = {smallest},"), ex.Message);
        }
    }

    private sealed record Draw(int Size, bool Fails);
}
