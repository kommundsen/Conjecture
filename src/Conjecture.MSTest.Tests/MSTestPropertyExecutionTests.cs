// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Conjecture.MSTest.Tests;

file sealed class PositiveInts : IStrategyProvider<int>
{
    public Strategy<int> Create() => Strategy.Integers(1, int.MaxValue);
}

/// <summary>
/// Integration tests for the MSTest [PropertyTest] execution pipeline.
/// [PropertyTest]-decorated methods ARE the tests — MSTest discovers them,
/// the attribute runs the property loop via PropertyTestAttribute.Execute.
/// </summary>
[TestClass]
public class MSTestPropertyExecutionTests
{
    // --- Self-exercising [PropertyTest] tests (meaningful once PropertyTestAttribute.Execute is wired) ---

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 20, Seed = 1)]
    public void IntParameter_NoAssertion_Passes(int x) { }

    [PropertyTest(MaxExamples = 20, Seed = 1)]
    public async Task AsyncTaskReturn_NoAssertion_Passes(int x)
    {
        await Task.Yield();
        _ = x;
    }

    [PropertyTest(MaxExamples = 10, Seed = 1)]
    public void FromAttribute_PositiveInts_OnlyPositiveValues([From<PositiveInts>] int x)
    {
        Assert.IsTrue(x > 0);
    }

    [PropertyTest(MaxExamples = 5, Seed = 1)]
    [Sample(0, 0)]
    public void SampleAttribute_ExplicitCaseRunsAlongGenerated(int a, int b)
    {
        _ = a;
        _ = b;
    }
#pragma warning restore IDE0060

    // --- Unit tests for PropertyTestMethodAttribute helper methods ---

    [TestMethod]
    public void ComputeTestId_ReturnsNonNullHash()
    {
        var method = typeof(MSTestPropertyExecutionTests)
            .GetMethod(nameof(IntParameter_NoAssertion_Passes))!;

        var hash = TestCaseHelper.ComputeTestId(method);

        Assert.IsNotNull(hash);
        Assert.AreNotEqual(string.Empty, hash);
    }

    [TestMethod]
    public void ComputeTestId_SameMethod_ReturnsSameHash()
    {
        var method = typeof(MSTestPropertyExecutionTests)
            .GetMethod(nameof(IntParameter_NoAssertion_Passes))!;

        var hash1 = TestCaseHelper.ComputeTestId(method);
        var hash2 = TestCaseHelper.ComputeTestId(method);

        Assert.AreEqual(hash1, hash2);
    }

    [TestMethod]
    public void ComputeTestId_DifferentMethods_ReturnDifferentHashes()
    {
        var method1 = typeof(MSTestPropertyExecutionTests)
            .GetMethod(nameof(IntParameter_NoAssertion_Passes))!;
        var method2 = typeof(MSTestPropertyExecutionTests)
            .GetMethod(nameof(AsyncTaskReturn_NoAssertion_Passes))!;

        var hash1 = TestCaseHelper.ComputeTestId(method1);
        var hash2 = TestCaseHelper.ComputeTestId(method2);

        Assert.AreNotEqual(hash1, hash2);
    }

    // --- Direct TestRunner tests ---

    [TestMethod]
    public async Task FailingPredicate_ProducesFailingResult()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, Seed = 1UL };
        var result = await TestRunner.Run(settings, _ =>
            throw new InvalidOperationException("always fails"));

        Assert.IsFalse(result.Passed);
        Assert.IsNotNull(result.Counterexample);
    }

    [TestMethod]
    public async Task SameSeed_ProducesSameCounterexample()
    {
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 42UL };

        var run1 = await TestRunner.Run(settings, data =>
        {
            var v = data.NextInteger(0, 100);
            if (v > 70) { throw new Exception("fail"); }
        });

        var run2 = await TestRunner.Run(settings, data =>
        {
            var v = data.NextInteger(0, 100);
            if (v > 70) { throw new Exception("fail"); }
        });

        Assert.IsTrue(
            run1.Counterexample!.Select(n => n.Value)
                .SequenceEqual(run2.Counterexample!.Select(n => n.Value)));
    }

    [TestMethod]
    public async Task MaxExamples5_RunsExactly5Times()
    {
        var count = 0;
        ConjectureSettings settings = new() { MaxExamples = 5, Seed = 1UL };
        await TestRunner.Run(settings, _ => count++);
        Assert.AreEqual(5, count);
    }

    // --- BuildFailureMessage tests ---

#pragma warning disable IDE0060
    private static void PropertyWithInt(int x) { }
    private static void PropertyWithIntAndBool(int x, bool flag) { }
#pragma warning restore IDE0060

    private static ParameterInfo[] Params(string methodName) =>
        typeof(MSTestPropertyExecutionTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

    [TestMethod]
    public async Task BuildFailureMessage_IntParam_ContainsParamNameAndValue()
    {
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 1UL };
        var parameters = Params(nameof(PropertyWithInt));

        var result = await TestRunner.Run(settings, data =>
        {
            var x = Strategy.Integers<int>().Generate(data);
            if (x > 5) { throw new Exception("fail"); }
        });

        Assert.IsFalse(result.Passed);
        var message = TestCaseHelper.BuildFailureMessage(result, parameters);
        Assert.IsTrue(message.Contains("x ="), $"Expected 'x =' in: {message}");
    }

    [TestMethod]
    public async Task BuildFailureMessage_ContainsSeedReproductionLine()
    {
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 0xDEADBEEFUL };
        var parameters = Params(nameof(PropertyWithInt));

        var result = await TestRunner.Run(settings, data =>
        {
            var x = Strategy.Integers<int>().Generate(data);
            if (x > 5) { throw new Exception("fail"); }
        });

        Assert.IsFalse(result.Passed);
        var message = TestCaseHelper.BuildFailureMessage(result, parameters);
        Assert.IsTrue(
            message.Contains("Reproduce with: [PropertyTest(Seed = 0xDEADBEEF)]"),
            $"Expected seed line in: {message}");
    }

    [TestMethod]
    public async Task BuildFailureMessage_MultipleParams_ContainsAllParamNames()
    {
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 7UL };
        var parameters = Params(nameof(PropertyWithIntAndBool));

        var result = await TestRunner.Run(settings, data =>
        {
            _ = Strategy.Integers<int>().Generate(data);
            _ = Strategy.Booleans().Generate(data);
            throw new Exception("always fail");
        });

        Assert.IsFalse(result.Passed);
        var message = TestCaseHelper.BuildFailureMessage(result, parameters);
        Assert.IsTrue(message.Contains("x ="), $"Expected 'x =' in: {message}");
        Assert.IsTrue(message.Contains("flag ="), $"Expected 'flag =' in: {message}");
    }
}