// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using Xunit;

namespace Conjecture.SelfTests;

/// <summary>Shrinks and saves the failures of strategies that Conjecture made up itself.</summary>
public class RandomStrategySelfTests
{
    public enum Bug
    {
        LongText,
        HighCharacter,
        UnluckyText,
        ManyDigits,
    }

    [PropertyTest(MaxExamples = 200)]
    public async Task Failure_IsShrunkToOneThatFailsAgain(
        [From<StrategyShapes>] StrategyShape shape, Bug bug, [FromMethod(nameof(Limits))] int limit, ulong seed)
    {
        var strategy = shape.Make();
        void Test(ConjectureData data)
        {
            if (Fails(strategy.Generate(data), bug, limit))
            {
                throw new InvalidOperationException("The bug.");
            }
        }

        var result = await Run(Test, seed);
        Property.Assume(result is { Passed: false });

        Assert.Null(result!.ShrinkingError);
        Assert.Equal(Status.Interesting, SelfTestHelpers.Replay(result.Counterexample!, Test));
        Assert.All(result.Counterexample!, static node => Assert.True(
            node.Kind == IRNodeKind.CommandStart || (node.Value >= node.Min && node.Value <= node.Max)));

        // The same seed gives the same example.
        Assert.Equal(result.Counterexample, (await Run(Test, seed))!.Counterexample);

        // So does the saved file.
        using TemporaryFolder folder = new();
        ExampleDatabase database = new(folder.Path);
        database.Save("test", result.Counterexample!);
        Assert.Equal(result.Counterexample, database.Load("test")![0]);
    }

    [PropertyTest]
    public async Task DamagedFile_IsNoFailure([From<StrategyShapes>] StrategyShape shape, [From<FileLines>] List<string> lines)
    {
        using TemporaryFolder folder = new();
        File.WriteAllLines(Path.Combine(folder.Path, "test.conjecture.txt"), lines);
        var strategy = shape.Make();

        var result = await TestRunner.Run(
            new ConjectureSettings { MaxExamples = 5 }, data => strategy.Generate(data), new ExampleDatabase(folder.Path), "test")
            .Catching();

        Assert.True(result is null or { Passed: true });
    }

    [PropertyTest]
    public void SameChoices_GiveEqualValues([From<StrategyShapes>] StrategyShape shape, ulong seed, ulong otherSeed)
    {
        var first = Sample(shape, seed);
        var again = Sample(shape, seed);
        var other = Sample(shape, otherSeed);

        Assert.Null(ValueDifference.Find(first, again));
        Assert.Equal(ValueDifference.Find(first, other) is null, ValueDifference.Find(other, first) is null);
    }

    private static Strategy<int> Limits()
    {
        return Strategy.Integers(0, 60);
    }

    private static object Sample(StrategyShape shape, ulong seed)
    {
        try
        {
            return shape.Make().Generate(ConjectureData.ForGeneration(new SplittableRandom(seed)));
        }
        catch (UnsatisfiedAssumptionException)
        {
            // The filters rejected everything.
            Property.Assume(false);
            throw;
        }
    }

    private static Task<TestRunResult?> Run(Action<ConjectureData> test, ulong seed)
    {
        ConjectureSettings settings = new() { Seed = seed, MaxExamples = 30, SaveExamples = false, ExplainFailures = false };
        return TestRunner.Run(settings, test).Catching();
    }

    private static bool Fails(object value, Bug bug, int limit)
    {
        var text = ValueDisplay.Format(value);
        return bug switch
        {
            Bug.LongText => text.Length > limit,
            Bug.HighCharacter => text.Any(c => c > limit + 40),
            Bug.UnluckyText => text.Aggregate(17u, static (hash, c) => (hash * 31) + c) % (uint)((limit % 9) + 2) == 0,
            _ => text.Count(char.IsDigit) > limit % 12,
        };
    }

    /// <summary>Lines that look like those of a saved example, and others.</summary>
    private sealed class FileLines : IStrategyProvider<List<string>>
    {
        public Strategy<List<string>> Create()
        {
            var kind = Strategy.OneOf(Strategy.Enums<IRNodeKind>().Select(static x => x.ToString()), Strategy.Integers(-3, 12).Select(static x => $"{x}"));
            var node = Strategy.Tuples(kind, Strategy.Integers<ulong>(), Strategy.Integers<ulong>(0, 9), Strategy.Integers<ulong>())
                .Select(static x => $"{x.Item1} {x.Item2} {x.Item3} {x.Item4}");
            return Strategy.Lists(
                Strategy.OneOf(node, Strategy.Strings(), Strategy.Constant("# The smallest example that fails in another way.")), 0, 6);
        }
    }

    private sealed class TemporaryFolder : IDisposable
    {
        internal string Path { get; } = Directory.CreateTempSubdirectory("conjecture-").FullName;

        public void Dispose()
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}