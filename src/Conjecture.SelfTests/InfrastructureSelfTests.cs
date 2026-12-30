// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Xunit;

using ShrinkEngine = Conjecture.Internal.Shrinker;

namespace Conjecture.SelfTests;

public class InfrastructureSelfTests
{
    private sealed class RandomBuffer : IStrategyProvider<byte[]>
    {
        public Strategy<byte[]> Create()
        {
            return Strategy.Lists(Strategy.Integers<byte>(), minSize: 1, maxSize: 64)
               .Select(list => list.ToArray());
        }
    }

    private sealed class PositiveInt : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return Strategy.Integers<int>(1, 10_000);
        }
    }

    private sealed class NonNegativeInt : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return Strategy.Integers<int>(0, 1_000);
        }
    }

    [PropertyTest(MaxExamples = 30)]
    public void DatabaseRoundTrip_SaveThenLoad_ReturnsSameValues([From<RandomBuffer>] byte[] buffer)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            ExampleDatabase db = new(tempDir);
            db.Save("key", [.. buffer.Select(static value => IRNode.ForInteger(value, 0, 255))]);
            Assert.Equal(buffer, Assert.Single(db.Load("key")!).Select(static node => (byte)node.Value));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { }
        }
    }

    [PropertyTest(MaxExamples = 100)]
    public void SettingsValidation_ValidValues_ConstructSuccessfully(
        [From<PositiveInt>] int maxExamples,
        [From<NonNegativeInt>] int maxUnsatisfiedRatio)
    {
        _ = new ConjectureSettings
        {
            MaxExamples = maxExamples,
            MaxUnsatisfiedRatio = maxUnsatisfiedRatio,
        };
    }

    // Verifies ShrinkCount in TestRunResult matches actual shrink iterations produced by
    // running Shrinker.ShrinkAsync independently on the same original counterexample.
    [PropertyTest]
    public async Task ReportingAccuracy_ShrinkCount_MatchesActualShrinkIterations()
    {
        ConjectureSettings settings = new() { Seed = 42ul, MaxExamples = 20, SaveExamples = false };

        static void Predicate(ConjectureData data)
        {
            var v = data.NextInteger(0, 1000);
            if (v > 10)
            {
                throw new InvalidOperationException("too big");
            }
        }

        var result = await TestRunner.Run(settings, Predicate);
        Assert.False(result.Passed);

        (var _, var independentCount) = await ShrinkEngine.ShrinkAsync(
            result.OriginalCounterexample!,
            nodes => new ValueTask<Status>(SelfTestHelpers.Replay(nodes, Predicate)));

        Assert.Equal(independentCount, result.ShrinkCount);
    }
}