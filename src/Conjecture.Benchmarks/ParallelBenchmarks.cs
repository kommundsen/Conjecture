// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;

using BenchmarkDotNet.Attributes;

namespace Conjecture.Benchmarks;

/// <summary>How long <see cref="Property.ForAllParallel{TSystem, TCommand}(Func{TSystem}, Strategy{TCommand}, Func{TSystem, TCommand, object?}, int, ConjectureSettings?, CancellationToken)"/> takes to pass, and to find a race and shrink it.</summary>
[MemoryDiagnoser]
[SimpleJob]
public class ParallelBenchmarks
{
    private static readonly Strategy<int> Keys = Strategy.Integers<int>(0, 3);

    [Benchmark]
    public async Task ForAllParallel_CorrectType()
    {
        await Property.ForAllParallel(static () => new ConcurrentDictionary<int, int>(), Keys, static (items, key) => items.TryAdd(key, key));
    }

    [Benchmark]
    public async Task<bool> ForAllParallel_Race()
    {
        try
        {
            await Property.ForAllParallel(static () => new Dictionary<int, int>(), Keys, static (items, key) => items.TryAdd(key, key));
            return false;
        }
        catch (PropertyFailedException)
        {
            return true;
        }
    }
}
