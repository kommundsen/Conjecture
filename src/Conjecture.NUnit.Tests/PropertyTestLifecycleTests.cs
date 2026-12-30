// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using NUnit.Framework;
using NUnit.Framework.Api;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;

#pragma warning disable IDE0060 // Properties must have a parameter.

namespace Conjecture.NUnit.Tests;

/// <summary>Runs properties through NUnit itself, and looks at when it runs the setup and the cleanup.</summary>
[TestFixture]
[NonParallelizable]
public class PropertyTestLifecycleTests
{
    private static readonly List<string> Events = [];

    [SetUp]
    public void ClearEvents()
    {
        Events.Clear();
    }

    [Test]
    public void SetUpAndTearDown_RunForEachExample()
    {
        var result = Run(typeof(WithSetUp), nameof(WithSetUp.Passes));

        Assert.That(result.ResultState, Is.EqualTo(ResultState.Success), result.Message);
        Assert.That(Events, Is.EqualTo(Enumerable.Repeat<string[]>(["set up", "test 1", "tear down"], 6).SelectMany(static e => e)));
    }

    [Test]
    public void InstancePerTestCase_MakesAnInstanceForEachExample()
    {
        var result = Run(typeof(WithInstances), nameof(WithInstances.Passes));

        Assert.That(result.ResultState, Is.EqualTo(ResultState.Success), result.Message);
        Assert.That(Events, Is.EqualTo(Enumerable.Repeat<string[]>(["constructor", "test 1", "dispose"], 5).SelectMany(static e => e)));
    }

    [Test]
    public void FailingProperty_ShowsTheSmallestExample()
    {
        var result = Run(typeof(WithSetUp), nameof(WithSetUp.Fails));

        Assert.That(result.ResultState, Is.EqualTo(ResultState.Failure));
        Assert.That(result.Message, Does.Contain("x = 100").And.Contain("But was:  100").And.Not.Contain("Multiple failures"));
        Assert.That(Events[^1], Is.EqualTo("tear down"));
    }

    [Test]
    public void FailingSetUp_IsNoCounterexample()
    {
        var result = Run(typeof(WithBrokenSetUp), nameof(WithBrokenSetUp.NeverRuns));

        Assert.That(result.ResultState.Status, Is.EqualTo(TestStatus.Failed));
        Assert.That(result.ResultState.Site, Is.EqualTo(FailureSite.SetUp));
        Assert.That(result.Message, Does.Contain("no database").And.Not.Contain("example"));
    }

    [Test]
    public void IgnoreInSetUp_SkipsTheTest()
    {
        var result = Run(typeof(WithIgnoringSetUp), nameof(WithIgnoringSetUp.NeverRuns));

        Assert.That(result.ResultState.Status, Is.EqualTo(TestStatus.Skipped));
        Assert.That(result.Message, Does.Contain("not here"));
    }

    [Test]
    public void FailingTearDown_FailsTheExample()
    {
        var result = Run(typeof(WithBrokenTearDown), nameof(WithBrokenTearDown.UsesNumber));

        Assert.That(result.ResultState.Status, Is.EqualTo(TestStatus.Failed));
        Assert.That(result.Message, Does.Contain("x = 100").And.Contain("100 was left behind"));
    }

    [Test]
    public void Deadline_StopsAnAsyncExample()
    {
        var result = Run(typeof(WithSetUp), nameof(WithSetUp.Hangs));

        Assert.That(result.Message, Does.Contain("deadline of 100 ms"));
        Assert.That(result.Duration, Is.LessThan(10));
    }

    [Test]
    public void Output_IsShownOnce()
    {
        var result = Run(typeof(WithSetUp), nameof(WithSetUp.Writes));

        Assert.That(result.Output.Split("from the example").Length - 1, Is.EqualTo(1));
    }

    [TestCase(typeof(WithSlowSetUp))]
    [TestCase(typeof(WithSlowConstructor))]
    public void SlowSetUp_SuggestsToRunItOnce(Type fixture)
    {
        var result = Run(fixture, nameof(WithSlowSetUp.IsFast));

        Assert.That(result.ResultState, Is.EqualTo(ResultState.Success), result.Message);
        Assert.That(result.Output, Does.Contain("Setup and cleanup took").And.Contain("each of 20 examples").And.Contain("[OneTimeSetUp]"));
    }

    [Test]
    public void SlowTest_IsNotBlamedOnTheSetUp()
    {
        var result = Run(typeof(WithSetUp), nameof(WithSetUp.IsSlow));

        Assert.That(result.Output, Does.Not.Contain("Setup and cleanup"));
    }

    [Test]
    public void TwoBugs_ShowsBothInOneMessage()
    {
        var result = Run(typeof(WithSetUp), nameof(WithSetUp.HasTwoBugs));

        Assert.That(result.Message, Does.StartWith("Found 2 different failures.").And.Contain("x = -1").And.Contain("x = 101"));
    }

    [Test]
    public void KnownBugs_PassAndAreInTheOutput()
    {
        var result = Run(typeof(WithSetUp), nameof(WithSetUp.HasAKnownBug));

        Assert.That(result.ResultState, Is.EqualTo(ResultState.Success), result.Message);
        Assert.That(result.Output, Does.Contain("known bug \"#1\": skipped").And.Contain("known bug \"#2\": skipped"));
    }

    [Test]
    public void PropertyInATest_WritesToTheOutput()
    {
        var result = Run(typeof(WithSetUp), nameof(WithSetUp.PlainTestWithAFixedBug));

        Assert.That(result.Output, Does.Contain("known bug \"#3\": may be fixed"));
    }

    private static ITestResult Run(Type fixture, string method)
    {
        NUnitTestAssemblyRunner runner = new(new DefaultTestAssemblyBuilder());
        runner.Load(fixture.Assembly, new Dictionary<string, object> { ["NumberOfTestWorkers"] = 0 });
        var result = runner.Run(TestListener.NULL, TestFilter.FromXml($"<filter><test>{fixture.FullName}.{method}</test></filter>"));
        while (result.HasChildren)
        {
            result = result.Children.Single();
        }

        return result;
    }

    // Explicit, so that only the tests above run them.
    [Explicit]
    public class WithSetUp
    {
        private bool hasRun;
        private int examples;

        [SetUp]
        public void SetUp()
        {
            examples = 0;
            Events.Add("set up");
        }

        [TearDown]
        public void TearDown()
        {
            Events.Add("tear down");
        }

        [PropertyTest(Seed = 1, SaveExamples = false)]
        public void HasTwoBugs(int x)
        {
            Assert.That(x, Is.GreaterThanOrEqualTo(0));
            Assert.That(x, Is.LessThanOrEqualTo(100));
        }

        [PropertyTest(Seed = 1, SaveExamples = false)]
        public void HasAKnownBug(int x)
        {
            Property.KnownBug("#1", x < 0);
            Property.KnownBug("#2", exception => exception is AssertionException && x > 100);
            HasTwoBugs(x);
        }

        [Test]
        public async Task PlainTestWithAFixedBug()
        {
            await Property.ForAll(Strategy.Integers<int>(), static _ => Property.KnownBug("#3", true));
        }

        [PropertyTest(MaxExamples = 5, Seed = 1)]
        [Example(1)]
        public void Passes(int x)
        {
            Events.Add($"test {++examples}");
        }

        [PropertyTest(Seed = 1, SaveExamples = false)]
        public void Fails(int x)
        {
            Assert.That(x, Is.LessThan(100));
        }

        [PropertyTest(Seed = 1, SaveExamples = false, DeadlineMilliseconds = 100)]
        public async Task Hangs(int x)
        {
            // The first example would get 30 seconds.
            if (hasRun)
            {
                await Task.Delay(TimeSpan.FromSeconds(30));
            }

            hasRun = true;
        }

        [PropertyTest(MaxExamples = 20, Seed = 1)]
        public void IsSlow(int x)
        {
            Thread.Sleep(60);
        }

        [PropertyTest(MaxExamples = 1, Seed = 1)]
        public void Writes(int x)
        {
            TestContext.Out.WriteLine("from the example");
        }
    }

    [Explicit]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public sealed class WithInstances : IDisposable
    {
        private int examples;

        public WithInstances()
        {
            Events.Add("constructor");
        }

        [PropertyTest(MaxExamples = 5, Seed = 1)]
        public void Passes(int x)
        {
            Events.Add($"test {++examples}");
        }

        public void Dispose()
        {
            Events.Add("dispose");
        }
    }

    [Explicit]
    public class WithSlowSetUp
    {
        [SetUp]
        public void SetUp()
        {
            Thread.Sleep(60);
        }

        [PropertyTest(MaxExamples = 20, Seed = 1)]
        public void IsFast(int x) { }
    }

    [Explicit]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public class WithSlowConstructor
    {
        public WithSlowConstructor()
        {
            Thread.Sleep(60);
        }

        [PropertyTest(MaxExamples = 20, Seed = 1)]
        public void IsFast(int x) { }
    }

    [Explicit]
    public class WithBrokenSetUp
    {
        [SetUp]
        public void SetUp()
        {
            throw new InvalidOperationException("no database");
        }

        [PropertyTest(Seed = 1)]
        public void NeverRuns(int x) { }
    }

    [Explicit]
    public class WithIgnoringSetUp
    {
        [SetUp]
        public void SetUp()
        {
            Assert.Ignore("not here");
        }

        [PropertyTest(Seed = 1)]
        public void NeverRuns(int x) { }
    }

    [Explicit]
    public class WithBrokenTearDown
    {
        private int number;

        [TearDown]
        public void TearDown()
        {
            if (number >= 100)
            {
                throw new InvalidOperationException($"{number} was left behind");
            }
        }

        [PropertyTest(Seed = 1, SaveExamples = false)]
        public void UsesNumber(int x)
        {
            number = x;
        }
    }
}
