// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

internal static class Shrunk
{
    /// <summary>The value that a failing test ends with, for each of the first <paramref name="seeds"/> seeds that find a failure.</summary>
    internal static async Task<List<T>> Values<T>(Strategy<T> strategy, Func<T, bool> passes, int seeds = 20)
    {
        List<T> shrunk = [];
        for (var seed = 1UL; seed <= (ulong)seeds; seed++)
        {
            var result = await TestRunner.Run(new() { MaxExamples = 300, Seed = seed }, data =>
            {
                if (!passes(strategy.Generate(data)))
                {
                    throw new InvalidOperationException("fails");
                }
            });
            if (!result.Passed)
            {
                shrunk.Add(strategy.Generate(ConjectureData.ForRecord(result.Counterexample!)));
            }
        }

        Assert.NotEmpty(shrunk);
        return shrunk;
    }
}
