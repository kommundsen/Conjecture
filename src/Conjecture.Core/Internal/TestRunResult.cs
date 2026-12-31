// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

internal sealed class TestRunResult
{
    internal bool Passed { get; }
    internal IReadOnlyList<IRNode>? Counterexample { get; }
    internal IReadOnlyList<IRNode>? OriginalCounterexample { get; }
    /// <summary><see langword="null"/> when the failure comes from the example database, since no seed produced it.</summary>
    internal ulong? Seed { get; }
    internal long ExampleCount { get; }
    internal int ShrinkCount { get; }
    /// <summary>What the smallest failing example threw.</summary>
    internal Exception? Failure { get; }
    internal string? FailureStackTrace => Failure?.StackTrace;
    /// <summary>A sentence that says what ended shrinking early, or <see langword="null"/> if nothing did.</summary>
    internal string? WhyShrinkingStopped { get; }
    /// <summary>The bug in Conjecture that shrinking or explaining ran into, if any, so that a smaller failing example may exist.</summary>
    internal Exception? ShrinkingError { get; }
    internal IReadOnlyDictionary<string, double>? TargetingScores { get; }

    /// <summary>Which other values fail. <see langword="null"/> when that is turned off or not known.</summary>
    internal Explanation? Explanation { get; }

    /// <summary>The examples that failed in other ways, one for each. They have no others themselves.</summary>
    internal IReadOnlyList<TestRunResult> OtherFailures { get; private init; } = [];

    private TestRunResult(bool passed, IReadOnlyList<IRNode>? counterexample, IReadOnlyList<IRNode>? originalCounterexample, ulong? seed, long exampleCount, int shrinkCount, Exception? failure, string? whyShrinkingStopped, IReadOnlyDictionary<string, double>? targetingScores = null, Explanation? explanation = null, Exception? shrinkingError = null)
    {
        Passed = passed;
        Counterexample = counterexample;
        OriginalCounterexample = originalCounterexample;
        Seed = seed;
        ExampleCount = exampleCount;
        ShrinkCount = shrinkCount;
        Failure = failure;
        WhyShrinkingStopped = whyShrinkingStopped;
        TargetingScores = targetingScores;
        Explanation = explanation;
        ShrinkingError = shrinkingError;
    }

    internal static TestRunResult Pass(ulong seed, long exampleCount, IReadOnlyDictionary<string, double>? targetingScores = null)
    {
        return new(true, null, null, seed, exampleCount, 0, null, null, targetingScores);
    }

    internal static TestRunResult Fail(IReadOnlyList<IRNode> counterexample, IReadOnlyList<IRNode> originalCounterexample, ulong? seed, long exampleCount, int shrinkCount, Exception? failure = null, string? whyShrinkingStopped = null, Explanation? explanation = null, Exception? shrinkingError = null)
    {
        return new(false, counterexample, originalCounterexample, seed, exampleCount, shrinkCount, failure, whyShrinkingStopped, explanation: explanation, shrinkingError: shrinkingError);
    }

    internal static TestRunResult WithExtraExamples(TestRunResult result, int extraCount)
    {
        return new(result.Passed, result.Counterexample, result.OriginalCounterexample, result.Seed, result.ExampleCount + extraCount, result.ShrinkCount, result.Failure, result.WhyShrinkingStopped, result.TargetingScores, result.Explanation, result.ShrinkingError)
        {
            OtherFailures = [.. result.OtherFailures.Select(other => WithExtraExamples(other, extraCount))],
        };
    }

    internal static TestRunResult WithOtherFailures(TestRunResult result, IEnumerable<TestRunResult> others)
    {
        return new(result.Passed, result.Counterexample, result.OriginalCounterexample, result.Seed, result.ExampleCount, result.ShrinkCount, result.Failure, result.WhyShrinkingStopped, result.TargetingScores, result.Explanation, result.ShrinkingError)
        {
            OtherFailures = [.. others],
        };
    }
}