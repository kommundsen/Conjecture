// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Commands;

#pragma warning disable IDE0060 // Properties must have a parameter.

namespace Conjecture.NUnit.Tests;

/// <summary>How NUnit's own ways to end a test work inside a property.</summary>
[TestFixture]
public class PropertyTestOutcomeTests
{
    [Test]
    public void FailedAssertion_MessageHasOnlyTheSmallestExample()
    {
        var result = Run(nameof(Fixture.Fails));

        Assert.That(result.ResultState, Is.EqualTo(ResultState.Failure));
        Assert.That(Regex.Count(result.Message, "But was:"), Is.EqualTo(1));
        Assert.That(result.Message, Does.Contain("But was:  100"));
    }

    [Test]
    public void FailedInvariant_MessageHasOnlyTheSmallestExample()
    {
        var result = Run(nameof(Fixture.RunsMachine));

        Assert.That(result.ResultState, Is.EqualTo(ResultState.Failure));
        Assert.That(Regex.Count(result.Message, "But was:"), Is.EqualTo(1));
        Assert.That(result.Message, Does.Contain("run = 3 steps").And.Not.Contain("Multiple failures"));
        Assert.That(result.AssertionResults, Is.Empty);
    }

    [Test]
    public async Task FailedAssertion_InForAll_MessageHasOnlyTheSmallestExample()
    {
        using TestExecutionContext.IsolatedContext isolated = new();

        var failure = await CatchAsync<PropertyFailedException>(
            static () => Property.ForAll(Strategy.Integers<int>(), static x => Assert.That(x, Is.LessThan(100)), new() { Seed = 1 }));

        Assert.That(Regex.Count(failure.ToString(), "But was:"), Is.EqualTo(1));
        Assert.That(TestExecutionContext.CurrentContext.CurrentResult.AssertionResults, Is.Empty);
    }

    [Test]
    public async Task FailedInvariant_InForAll_MessageHasOnlyTheSmallestExample()
    {
        using TestExecutionContext.IsolatedContext isolated = new();

        var failure = await CatchAsync<PropertyFailedException>(
            static () => Property.ForAll(Machine(), static _ => { }, new() { Seed = 1 }));

        Assert.That(Regex.Count(failure.ToString(), "But was:"), Is.EqualTo(1));
        Assert.That(TestExecutionContext.CurrentContext.CurrentResult.AssertionResults, Is.Empty);
    }

    [Test]
    public async Task ForAll_InAssertMultiple_KeepsTheFailedAssertions()
    {
        using TestExecutionContext.IsolatedContext isolated = new();

        // Inside Assert.Multiple, a failed assertion doesn't throw, so the property can't see it.
        await CatchAsync<MultipleAssertException>(static () => Assert.MultipleAsync(
            static () => Property.ForAll(Strategy.Constant(1), static x => Assert.That(x, Is.Zero), new() { MaxExamples = 1 })));
    }

    [Test]
    public void SlowExample_MessageShowsItAndTheSeed()
    {
        var result = Run(nameof(Fixture.IsSlow));

        Assert.That(result.ResultState.Status, Is.EqualTo(TestStatus.Failed));
        Assert.That(result.Message, Does.Contain("deadline of 20 ms").And.Contain("x = ").And.Contain("[PropertyTest(Seed = 0x1)]"));
    }

    [Test]
    public void TestName_HasNoArguments()
    {
        var test = ((ITestBuilder)new PropertyTestAttribute()).BuildFrom(new MethodWrapper(typeof(Fixture), nameof(Fixture.Fails)), null).Single();

        Assert.That(test.Name, Is.EqualTo("Fails"));
        Assert.That(test.FullName, Does.EndWith("Fixture.Fails"));
    }

    [Test]
    public void Output_OfTheExamples_IsKept()
    {
        var result = Run(nameof(Fixture.Writes));

        Assert.That(result.Output, Does.Contain("from the example"));
    }

    [Test]
    public void Output_SaysWhatWasTested()
    {
        var result = Run(nameof(Fixture.HasLabel));

        Assert.That(result.ResultState, Is.EqualTo(ResultState.Success));
        Assert.That(result.Output, Does.Contain("Tested 101 examples.").And.Contain("  x: below -1000 ").And.Contain("  positive: "));
    }

    [Test]
    public void RareLabel_FailsTheTest()
    {
        var result = Run(nameof(Fixture.HasRareLabel));

        Assert.That(result.ResultState.Status, Is.EqualTo(TestStatus.Failed));
        Assert.That(result.Message, Does.Contain("had the label \"never\", but the test asks for at least 10%"));
    }

    [Test]
    public void FailedExampleFromMethod_ShowsItsArguments()
    {
        var result = Run(nameof(Fixture.ExampleFromMethodFails));

        Assert.That(result.ResultState.Status, Is.EqualTo(TestStatus.Failed));
        Assert.That(result.Message, Does.Contain("price = Price { Currency = \"EUR\", Amount = 100 }"));
    }

    [Test]
    public void AssertPass_PassesTheExample()
    {
        Assert.That(Run(nameof(Fixture.CallsPass)).ResultState, Is.EqualTo(ResultState.Success));
    }

    [Test]
    public void AssertIgnore_SkipsTheTest()
    {
        var result = Run(nameof(Fixture.CallsIgnore));

        Assert.That(result.ResultState, Is.EqualTo(ResultState.Ignored));
        Assert.That(result.Message, Is.EqualTo("not here"));
    }

    [Test]
    public void AssumeThat_RejectsTheExample()
    {
        Assert.That(Run(nameof(Fixture.CallsAssumeThat)).ResultState, Is.EqualTo(ResultState.Success));
    }

    [Test]
    public void Maximize_InSample_DoesNothing()
    {
        Assert.That(Run(nameof(Fixture.Maximizes)).ResultState, Is.EqualTo(ResultState.Success));
    }

    /// <summary>Works with every version of NUnit. Its own method returns the exception in version 4, and a task in version 5.</summary>
    private static async Task<T> CatchAsync<T>(Func<Task> action)
        where T : Exception
    {
        try
        {
            await action();
        }
        catch (T exception)
        {
            return exception;
        }

        throw new AssertionException($"There was no {typeof(T).Name}.");
    }

    private static TestResult Run(string methodName)
    {
        PropertyTestAttribute attribute = new() { Seed = 1UL, SaveExamples = false, DeadlineMilliseconds = methodName == nameof(Fixture.IsSlow) ? 20 : 0 };
        var test = ((ITestBuilder)attribute).BuildFrom(new MethodWrapper(typeof(Fixture), methodName), null).Single();
        using TestExecutionContext.IsolatedContext isolated = new();
        var context = TestExecutionContext.CurrentContext;
        context.CurrentTest = test;
        context.CurrentResult = test.MakeTestResult();
        context.TestObject = new Fixture();

        // NUnit wraps the test method first, and then the method with its setup and cleanup.
        var wrapper = (ICommandWrapper)attribute;
        return wrapper.Wrap(wrapper.Wrap(new EmptyTestCommand(test))).Execute(context);
    }

    private static Strategy<StateMachineRun<int>> Machine()
    {
        return Strategy.StateMachineRuns(new CountingMachine());
    }

    private sealed class CountingMachine : IStateMachine<int, string>
    {
        public int InitialState()
        {
            return 0;
        }

        public IEnumerable<Strategy<string>> Commands(int state)
        {
            yield return Strategy.Constant("add");
        }

        public int RunCommand(int state, string command)
        {
            return state + 1;
        }

        public void Invariant(int state)
        {
            Assert.That(state, Is.LessThan(3));
        }
    }

    private sealed class Machines : IStrategyProvider<StateMachineRun<int>>
    {
        public Strategy<StateMachineRun<int>> Create()
        {
            return Machine();
        }
    }

    private sealed record Price(string Currency, decimal Amount);

    private sealed class Fixture
    {
        [ExamplesFromMethod(nameof(Prices))]
        public void ExampleFromMethodFails([FromMethod(nameof(Cheap))] Price price)
        {
            Assert.That(price.Amount, Is.LessThan(100));
        }

        private static IEnumerable<Price> Prices()
        {
            return [new("NOK", 1), new("EUR", 100)];
        }

        private static Strategy<Price> Cheap()
        {
            return Strategy.Constant(new Price("NOK", 0));
        }

        public void RunsMachine([From<Machines>] StateMachineRun<int> run)
        {
        }

        public void IsSlow(int x)
        {
            Thread.Sleep(60);
        }

        public void Fails(int x)
        {
            Assert.That(x, Is.LessThan(100));
        }

        public void Writes(int x)
        {
            TestContext.Out.WriteLine($"from the example {x}");
        }

        [Example(1)]
        public void HasLabel(int x)
        {
            Property.Label("positive", x > 0);
        }

        [Example(1)]
        public void Maximizes(int x)
        {
            Property.Maximize(x);
        }

        public void HasRareLabel(int x)
        {
            Property.Label("never", false, atLeast: 0.1);
        }

        public void CallsPass(int x)
        {
            Assert.Pass($"{x} is fine");
        }

        public void CallsIgnore(int x)
        {
            Assert.Ignore("not here");
        }

        public void CallsAssumeThat(int x)
        {
            Assume.That(x, Is.GreaterThan(0));
            Assert.That(x, Is.GreaterThan(0));
        }
    }
}