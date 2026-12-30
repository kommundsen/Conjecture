// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using BenchmarkDotNet.Attributes;

using Conjecture.Internal;

namespace Conjecture.Benchmarks;

/// <summary>
/// Phase 1 strategy generation and formatter lookup baselines.
/// </summary>
[MemoryDiagnoser]
[SimpleJob]
public class Phase1GenerationBenchmarks
{
    private SplittableRandom rng = null!;
    private Strategy<double> doubles = null!;
    private Strategy<float> floats = null!;
    private Strategy<string> strings = null!;
    private Strategy<List<int>> lists = null!;

    [GlobalSetup]
    public void Setup()
    {
        rng = new SplittableRandom(42UL);
        doubles = Strategy.Doubles();
        floats = Strategy.Floats();
        strings = Strategy.Strings();
        lists = Strategy.Lists(Strategy.Integers<int>());
    }

    [Benchmark]
    public double FloatingPointDoubleNext()
    {
        var data = ConjectureData.ForGeneration(rng.Split());
        return doubles.Generate(data);
    }

    [Benchmark]
    public float FloatingPointFloatNext()
    {
        var data = ConjectureData.ForGeneration(rng.Split());
        return floats.Generate(data);
    }

    [Benchmark]
    public string StringNext()
    {
        var data = ConjectureData.ForGeneration(rng.Split());
        return strings.Generate(data);
    }

    [Params(5, 20)]
    public int ListSize { get; set; }

    [Benchmark]
    public List<int> ListNext()
    {
        var bounded = Strategy.Lists(Strategy.Integers<int>(), minSize: ListSize, maxSize: ListSize);
        var data = ConjectureData.ForGeneration(rng.Split());
        return bounded.Generate(data);
    }
}

/// <summary>
/// FormatterRegistry lookup baselines (hot path: already-registered type).
/// </summary>
[MemoryDiagnoser]
[SimpleJob]
public class FormatterRegistryBenchmarks
{
    [Benchmark]
    public string? GetInt()
    {
        return FormatterRegistry.Get<int>()?.Format(42);
    }

    [Benchmark]
    public string? GetDouble()
    {
        return FormatterRegistry.Get<double>()?.Format(3.14);
    }

    [Benchmark]
    public string? GetString()
    {
        return FormatterRegistry.Get<string>()?.Format("hello");
    }

    [Benchmark]
    public IValueFormatter<long>? GetUnregistered()
    {
        return FormatterRegistry.Get<long>();
    }
}

/// <summary>
/// ExampleDatabase Save/Load round-trip baselines.
/// </summary>
[MemoryDiagnoser]
[SimpleJob]
public class ExampleDatabaseBenchmarks
{
    private static readonly IRNode[] Nodes = [IRNode.ForInteger(5, 0, 100), IRNode.ForBoolean(true)];

    private string directory = null!;
    private ExampleDatabase db = null!;

    [GlobalSetup]
    public void Setup()
    {
        directory = Directory.CreateTempSubdirectory("conjecture").FullName;
        db = new(directory);
        db.Save("bench_test_id", Nodes);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        Directory.Delete(directory, recursive: true);
    }

    [Benchmark]
    public void Save()
    {
        db.Save("bench_test_id", Nodes);
    }

    [Benchmark]
    public object? Load()
    {
        return db.Load("bench_test_id");
    }
}