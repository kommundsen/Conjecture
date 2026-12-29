// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Shrinker;

/// <summary>Counts the runs instead of the time, because a busy machine is slower.</summary>
public class LongStringShrinkingTests
{
    private const int Length = 2_000;

    public static TheoryData<string, Func<string, bool>, string, int> Bugs => new()
    {
        { "long", static text => text.Length >= Length, new(' ', Length), 2_000 },
        { "many letters", static text => text.Count(char.IsLetter) >= Length, new('A', Length), 15_000 },
    };

    [Theory]
    [MemberData(nameof(Bugs))]
    public async Task LongString_ShrinksInFewRuns(string name, Func<string, bool> fails, string expected, int mostRuns)
    {
        var strategy = Strategy.Strings(maxLength: 6 * Length);
        var runs = 0;
        ConjectureSettings settings = new() { Seed = 1, MaxExamples = 1_000, SaveExamples = false, ExplainFailures = false };

        var result = await TestRunner.Run(settings, data =>
        {
            runs++;
            if (fails(strategy.Generate(data)))
            {
                throw new InvalidOperationException();
            }
        });

        Assert.False(result.Passed);

        // In a long string, some characters that don't matter can stay.
        var smallest = strategy.Generate(ConjectureData.ForRecord(result.Counterexample!));
        Assert.EndsWith(expected, smallest);
        Assert.Equal("", smallest[..^Length].Trim(' '));
        Assert.True(runs <= mostRuns, $"{name}: {runs} runs");
    }
}
