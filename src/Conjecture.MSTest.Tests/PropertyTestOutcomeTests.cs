// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Microsoft.VisualStudio.TestTools.UnitTesting;

#pragma warning disable IDE0060 // Properties must have a parameter.

namespace Conjecture.MSTest.Tests;

/// <summary>How MSTest's setup and its own ways to end a test work with a property.</summary>
[TestClass]
public class PropertyTestOutcomeTests
{
    private int examples;
    private bool initialized;

    [TestInitialize]
    public void Initialize()
    {
        initialized = true;
    }

    [PropertyTest(MaxExamples = 5, Seed = 1)]
    public void EachExample_GetsAnInitializedInstance(int x)
    {
        examples++;
        Assert.IsTrue(initialized);
        Assert.AreEqual(1, examples);
    }

    [PropertyTest(MaxExamples = 20, Seed = 1)]
    public void Assume_RejectsTheExample(int x)
    {
        Property.Assume(x > 0);
        Assert.IsTrue(x > 0);
    }

    [TestMethod]
    public async Task FailedProperty_KeepsWhatTheTestThrew()
    {
        var result = await Run(static x => x >= 100 ? new InvalidOperationException($"{x} is too large") : null);

        Assert.AreEqual(UnitTestOutcome.Failed, result.Outcome);
        Assert.Contains("System.InvalidOperationException: 100 is too large", result.TestFailureException!.Message);
        Assert.AreEqual("100 is too large", result.TestFailureException.InnerException!.Message);
    }

    [TestMethod]
    public async Task TwoBugs_ShowsBothInOneMessage()
    {
        var result = await Run(static x =>
            x > 100 ? new FormatException("large") : x < 0 ? new InvalidOperationException("negative") : null);

        var message = result.TestFailureException!.Message;
        Assert.StartsWith("Found 2 different failures.", message);
        Assert.Contains("x = -1", message);
        Assert.Contains("x = 101", message);
    }

    [PropertyTest(Seed = 1, SaveExamples = false)]
    public void KnownBugs_AreSkipped(int x)
    {
        Property.KnownBug("#1", x < 0);
        Property.KnownBug("#2", exception => exception is AssertFailedException && x > 100);
        Assert.IsTrue(x is >= 0 and <= 100);
    }

    [TestMethod]
    public void PropertyInATestMethod_WritesToTheOutput()
    {
        Assert.IsTrue(TestOutput.CreateLogger().IsEnabled(Microsoft.Extensions.Logging.LogLevel.Information));
    }

    [TestMethod]
    public async Task Result_HasTheDuration()
    {
        var result = await Run(static _ => null);

        Assert.IsGreaterThan(TimeSpan.Zero, result.Duration);
    }

    [TestMethod]
    public async Task AssertInconclusive_EndsTheTest()
    {
        var result = await Run(static _ => new AssertInconclusiveException("not here"), UnitTestOutcome.Inconclusive);

        Assert.AreEqual(UnitTestOutcome.Inconclusive, result.Outcome);
        Assert.Contains("not here", result.TestFailureException!.Message);
    }

    [TestMethod]
    public async Task FailedSample_ShowsItsArguments()
    {
        var result = await Run(static _ => new InvalidOperationException("wrong"), method: nameof(WithSample));

        Assert.Contains("x = 7", result.TestFailureException!.Message);
        Assert.Contains("wrong", result.TestFailureException.Message);
    }

    [TestMethod]
    public async Task FailedExampleFromMethod_ShowsItsArguments()
    {
        var result = await Run(static x => x == 9 ? new InvalidOperationException("wrong") : null, method: nameof(WithExamplesFromMethod));

        Assert.Contains("x = 9", result.TestFailureException!.Message);
        Assert.Contains("wrong", result.TestFailureException.Message);
    }

    [ExamplesFromMethod(nameof(Prices))]
    [PropertyTest(MaxExamples = 5, Seed = 1)]
    public void Records_FromMethod_ArePassed([FromMethod(nameof(NoPrice))] Price? price, int count)
    {
        Assert.AreEqual(price is null ? 0 : 1, price?.Amount ?? 0);
    }

    [TestMethod]
    public async Task PassedProperty_OutputSaysWhatItTested()
    {
        var result = await Run(static x =>
        {
            Property.Label("positive", x > 0);
            return null;
        }, method: nameof(WithSample));

        Assert.AreEqual(UnitTestOutcome.Passed, result.Outcome);
        Assert.Contains("Tested 101 examples.", result.LogOutput!);
        Assert.Contains("  x: below -1000 ", result.LogOutput!);
        Assert.Contains("  positive: ", result.LogOutput!);
    }

    [Example(5)]
    [PropertyTest(MaxExamples = 5, Seed = 1)]
    public void Maximize_InSample_DoesNothing(int x)
    {
        Property.Maximize(x);
    }

    [TestMethod]
    public async Task TooFewExamplesWithALabel_FailsTheTestAndKeepsTheOutput()
    {
        var result = await Run(static _ =>
        {
            Property.Label("never", false, atLeast: 0.5);
            return null;
        });

        Assert.AreEqual(UnitTestOutcome.Failed, result.Outcome);
        Assert.IsInstanceOfType<ConjectureException>(result.TestFailureException);
        Assert.Contains("had the label \"never\"", result.TestFailureException.Message);
        Assert.Contains("  never: never", result.LogOutput!);
    }

    private static async Task<TestResult> Run(
        Func<int, Exception?> test, UnitTestOutcome failure = UnitTestOutcome.Failed, string method = nameof(WithoutSample))
    {
        PropertyTestAttribute attribute = new() { Seed = 1UL, SaveExamples = false };
        var results = await attribute.ExecuteAsync(new FakeTestMethod(method, x =>
            test(x) is { } ex
                ? new TestResult { Outcome = failure, TestFailureException = ex }
                : new TestResult { Outcome = UnitTestOutcome.Passed }));
        return results.Single();
    }

    private static void WithoutSample(int x) { }

    [Example(7)]
    private static void WithSample(int x) { }

    [ExamplesFromMethod(nameof(EightAndNine))]
    private static void WithExamplesFromMethod(int x) { }

    private static IEnumerable<int> EightAndNine()
    {
        return [8, 9];
    }

    private static IEnumerable<(Price, int)> Prices()
    {
        return [(new("NOK", 1), 1)];
    }

    private static Strategy<Price?> NoPrice()
    {
        return Strategy.Constant<Price?>(null);
    }

    public sealed record Price(string Currency, decimal Amount);

    private sealed class FakeTestMethod(string name, Func<int, TestResult> invoke) : ITestMethod
    {
        public string TestMethodName => name;
        public string TestClassName => nameof(PropertyTestOutcomeTests);
        public Type ReturnType => typeof(void);
        public object?[]? Arguments => null;
        public ParameterInfo[] ParameterTypes => MethodInfo.GetParameters();
        public MethodInfo MethodInfo => typeof(PropertyTestOutcomeTests).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!;

        public Attribute[]? GetAllAttributes()
        {
            return [];
        }

        public TAttribute[] GetAttributes<TAttribute>()
            where TAttribute : Attribute
        {
            return [];
        }

        public Task<TestResult> InvokeAsync(object?[]? arguments)
        {
            return Task.FromResult(invoke((int)arguments![0]!));
        }
    }
}