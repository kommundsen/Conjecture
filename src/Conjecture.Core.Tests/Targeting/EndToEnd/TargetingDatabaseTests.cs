// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Targeting.EndToEnd;

public sealed class TargetingDatabaseTests : IDisposable
{
    // Strategy.Constant(0) draws no IR nodes per element, so HillClimber optimises only the size node.
    private static readonly Strategy<List<int>> ListStrategy =
        Strategy.Lists(Strategy.Constant(0), 0, 100);

    private readonly string tempDir;

    public TargetingDatabaseTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(tempDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task TargetingFailure_SavesCounterexampleToDatabase()
    {
        // No explicit Seed so Database remains active.
        // Gen budget = 9, targeting budget = 81 — HillClimber reliably climbs to >= 99.
        ConjectureSettings settings = new()
        {
            MaxExamples = 90,
            SaveExamples = true,
            UseTargeting = true,
            TargetingProportion = 0.9,
        };
        var testId = "targeting-db-stores";

        ExampleDatabase db = new(tempDir);
        var result = await TestRunner.Run(settings, data =>
        {
            var xs = ListStrategy.Generate(data);
            Property.Maximize(xs.Count);
            if (xs.Count >= 99)
            {
                throw new InvalidOperationException("xs too large");
            }
        }, db, testId);

        Assert.False(result.Passed);
        Assert.NotNull(db.Load(testId));
    }

    [Fact]
    public async Task TargetingFailure_SecondRun_ReplaysStoredBuffer()
    {
        ConjectureSettings settings = new()
        {
            MaxExamples = 90,
            SaveExamples = true,
            UseTargeting = true,
            TargetingProportion = 0.9,
        };
        var testId = "targeting-db-replay";

        ExampleDatabase db = new(tempDir);

        var first = await TestRunner.Run(settings, data =>
        {
            var xs = ListStrategy.Generate(data);
            Property.Maximize(xs.Count);
            if (xs.Count >= 99)
            {
                throw new InvalidOperationException("xs too large");
            }
        }, db, testId);

        Assert.False(first.Passed);

        var replayInvoked = false;
        var second = await TestRunner.Run(settings, data =>
        {
            if (data.IsReplay)
            {
                replayInvoked = true;
            }

            var xs = ListStrategy.Generate(data);
            Property.Maximize(xs.Count);
            if (xs.Count >= 99)
            {
                throw new InvalidOperationException("xs too large");
            }
        }, db, testId);

        Assert.False(second.Passed);
        Assert.True(replayInvoked, "stored counterexample should be replayed on second run");
    }

    [Fact]
    public async Task TargetingFailure_SeedReproduction_RefindsFailure()
    {
        // SaveExamples=false so the Seed property is not nullified by db logic.
        // Same seed must produce the same targeting path and re-find the failure.
        ConjectureSettings firstSettings = new()
        {
            MaxExamples = 200,
            SaveExamples = false,
            UseTargeting = true,
            TargetingProportion = 0.5,
        };

        var first = await TestRunner.Run(firstSettings, data =>
        {
            var xs = ListStrategy.Generate(data);
            Property.Maximize(xs.Count);
            if (xs.Count > 50)
            {
                throw new InvalidOperationException("xs too large");
            }
        });

        Assert.False(first.Passed);
        Assert.NotNull(first.Seed);

        ConjectureSettings replaySettings = new()
        {
            MaxExamples = firstSettings.MaxExamples,
            Seed = first.Seed,
            SaveExamples = false,
            UseTargeting = firstSettings.UseTargeting,
            TargetingProportion = firstSettings.TargetingProportion,
        };

        var replay = await TestRunner.Run(replaySettings, data =>
        {
            var xs = ListStrategy.Generate(data);
            Property.Maximize(xs.Count);
            if (xs.Count > 50)
            {
                throw new InvalidOperationException("xs too large");
            }
        });

        Assert.False(replay.Passed);
    }
}