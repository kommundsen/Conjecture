// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Xunit;
using Xunit.Sdk;
using Xunit.v3;

namespace Conjecture.Xunit.V3.Tests;

/// <summary>Runs properties through <see cref="PropertyTestCase"/> and looks at what xUnit is told.</summary>
public sealed class PropertyTestLifecycleTests
{
    private static readonly List<string> Events = [];

    internal sealed record Price(string Currency, decimal Amount);

    // Not public, so that xUnit doesn't run these properties itself.
#pragma warning disable xUnit1000, IDE0060
    internal sealed class Lifecycle : IAsyncLifetime, IDisposable
    {
        private int examples;

        public Lifecycle()
        {
            Events.Add("constructor");
        }

        public ValueTask InitializeAsync()
        {
            Events.Add("initialize");
            return ValueTask.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            Events.Add($"dispose after {examples} examples");
            return ValueTask.CompletedTask;
        }

        public void Dispose()
        {
            Events.Add("synchronous dispose");
        }

        [PropertyTest(MaxExamples = 5, Seed = 1)]
        public void Passes(int x)
        {
            examples++;
        }

        [PropertyTest(MaxExamples = 5, Seed = 1)]
        public void Fails(int x)
        {
            Assert.Fail("always");
        }
    }

    internal sealed class OnlyDisposable : IDisposable
    {
        public void Dispose()
        {
            Events.Add("synchronous dispose");
        }

        [PropertyTest(MaxExamples = 5, Seed = 1)]
        public void Passes(int x) { }
    }

    internal sealed class RecordsAttribute : BeforeAfterTestAttribute
    {
        public override void Before(MethodInfo methodUnderTest, IXunitTest test)
        {
            Events.Add("before");
        }

        public override void After(MethodInfo methodUnderTest, IXunitTest test)
        {
            Events.Add("after");
        }
    }

    internal sealed class Ordered : IDisposable
    {
        private static readonly AsyncLocal<string> Local = new();

        public Ordered()
        {
            Local.Value = "set";
            Events.Add("constructor");
        }

        [Records]
        [PropertyTest(MaxExamples = 1, Seed = 1)]
        public void Passes(int x)
        {
            Events.Add($"test of {TestContext.Current.TestClassInstance!.GetType().Name} sees {Local.Value}");
        }

        public void Dispose()
        {
            Events.Add("dispose");
        }
    }

    internal sealed class BrokenSetup
    {
        public BrokenSetup()
        {
            throw new InvalidOperationException("no database");
        }

        [PropertyTest(Seed = 1)]
        public void NeverRuns(int x) { }
    }

    internal sealed class BrokenCleanup : IDisposable
    {
        private int number;

        [PropertyTest(Seed = 1, SaveExamples = false)]
        public void UsesNumber(int x)
        {
            number = x;
        }

        public void Dispose()
        {
            if (number >= 100)
            {
                throw new InvalidOperationException($"{number} was left behind");
            }
        }
    }

    internal sealed class Skips
    {
        [PropertyTest(Seed = 1)]
        public void InTheTest(int x)
        {
            Assert.Skip("not here");
        }

        [PropertyTest(Seed = 1)]
        public async Task InAnAsyncTest(int x)
        {
            await Task.Yield();
            Assert.Skip("not here");
        }

        [PropertyTest(Seed = 1)]
        [Example(1)]
        public void InASample(int x)
        {
            Assert.SkipWhen(x == 1, "not here");
        }

        [PropertyTest(Seed = 1, SaveExamples = false)]
        public void OnSmallerExample([FromMethod(nameof(Numbers))] int x)
        {
            Assert.SkipWhen(x == 0, "zero");
            Assert.True(x < 10, $"{x} is too large");
        }

        internal static Strategy<int> Numbers()
        {
            return Strategy.Integers(0, 1000);
        }
    }

    internal static class Pages
    {
        internal static int For(int bytes)
        {
            return bytes == 40_961 ? 0 : 1;
        }
    }

    internal sealed class SlowContext : IDisposable
    {
        public SlowContext()
        {
            Thread.Sleep(30);
        }

        [PropertyTest(MaxExamples = 20, Seed = 1)]
        public void IsFast(int x) { }

        public void Dispose()
        {
            Thread.Sleep(30);
        }
    }

    internal sealed class Context
    {
        [PropertyTest(Seed = 1, SaveExamples = false)]
        public bool IsExplained(int x)
        {
            return x < 0;
        }

        [PropertyTest(Seed = 1, SaveExamples = false)]
        public void HasTwoBugs(int x)
        {
            TwoBugs(x);
        }

        [PropertyTest(Seed = 1, SaveExamples = false, ReportMultipleBugs = false)]
        public void ReportsOneBug(int x)
        {
            TwoBugs(x);
        }

        [PropertyTest(Seed = 1, SaveExamples = false)]
        public void HasAKnownBug(int x)
        {
            Property.KnownBug("#1", x < 0);
            Property.KnownBug("#2", exception => exception is FormatException);
            TwoBugs(x);
        }

        private static void TwoBugs(int x)
        {
            Assert.True(x >= 0, "negative");
            if (x > 100)
            {
                throw new FormatException("large");
            }
        }

        [PropertyTest(Seed = 1, SaveExamples = false, ExplainFailures = false)]
        public bool IsNotExplained(int x)
        {
            return x < 0;
        }

        [PropertyTest(Seed = 1, SaveExamples = false)]
        public bool TriesConstants(int x)
        {
            return Pages.For(x) > 0;
        }

        [PropertyTest(Seed = 1, SaveExamples = false, UseCodeConstants = false)]
        public bool TriesNoConstants(int x)
        {
            return Pages.For(x) > 0;
        }

        [PropertyTest(Seed = 1)]
        [Example(1)]
        public void HasLabel(int x)
        {
            Property.Label("positive", x > 0);
        }

        [PropertyTest(MaxExamples = 20, Seed = 1)]
        public void IsSlow(int x)
        {
            Thread.Sleep(60);
        }

        [PropertyTest(Seed = 1)]
        public void HasRareLabel(int x)
        {
            Property.Label("never", false, atLeast: 0.1);
        }

        [PropertyTest(Seed = 1)]
        [Example(1)]
        public void ExampleFails(int x)
        {
            throw new InvalidOperationException("outer", new InvalidOperationException("cause"));
        }

        [PropertyTest(Seed = 1)]
        [ExamplesFromMethod(nameof(Prices))]
        public void ExampleFromMethodFails([FromMethod(nameof(Cheap))] Price price, int count)
        {
            Assert.True(price.Amount < 100, $"{count} for {price.Amount} is too much");
        }

        private static IEnumerable<(Price, int)> Prices()
        {
            return [(new("NOK", 1), 1), (new("EUR", 100), 2)];
        }

        private static Strategy<Price> Cheap()
        {
            return Strategy.Constant(new Price("NOK", 0));
        }

        [PropertyTest(MaxExamples = 5, Seed = 1)]
        [Trait("speed", "fast")]
        public void HasTrait(int x)
        {
        }

        [PropertyTest(TimeLimitSeconds = 1)]
        public void IsCutShort(bool _)
        {
            Thread.Sleep(1100);
        }

        [PropertyTest(Seed = 1, SaveExamples = false, Timeout = 50)]
        public async Task TakesTooLong(int x)
        {
            await Task.Delay(TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken);
        }

        [PropertyTest(MaxExamples = 5, Seed = 1)]
        public void HasTestContext(int x)
        {
            Assert.Equal(nameof(HasTestContext), TestContext.Current.TestMethod?.MethodName);
        }

        [PropertyTest]
        public void HasNoStrategy([FromMethod("Gone")] int x) { }
    }
#pragma warning restore xUnit1000, IDE0060

    [Fact]
    public async Task PassingProperty_RunsSetupAndCleanupForEachExample()
    {
        Events.Clear();

        var messages = await Run<Lifecycle>(nameof(Lifecycle.Passes));

        Assert.Single(messages.OfType<ITestPassed>());
        Assert.Equal(Enumerable.Repeat<string[]>(["constructor", "initialize", "dispose after 1 examples"], 5).SelectMany(static e => e), Events);
    }

    [Fact]
    public async Task FailingProperty_StillCleansUp()
    {
        Events.Clear();

        var messages = await Run<Lifecycle>(nameof(Lifecycle.Fails));

        var failed = Assert.Single(messages.OfType<ITestFailed>());
        Assert.Contains("Falsifying example", failed.Messages[0]);
        Assert.StartsWith("dispose", Events[^1]);
    }

    [Fact]
    public async Task FailingProperty_ShowsTheFailureOnceWithoutInternalStackFrames()
    {
        var messages = await Run<Lifecycle>(nameof(Lifecycle.Fails));

        var failed = Assert.Single(messages.OfType<ITestFailed>());
        Assert.Contains("always", Assert.Single(failed.Messages));
        var frames = Assert.Single(failed.StackTraces)!.Split(Environment.NewLine);
        Assert.All(frames, static frame => Assert.DoesNotContain("Conjecture.Internal.", frame));
        Assert.Contains($"{nameof(Lifecycle)}.{nameof(Lifecycle.Fails)}(", frames[^1]);
    }

    [Fact]
    public async Task FailingSample_ShowsTheInnerExceptionOfTheFailure()
    {
        var messages = await Run<Context>(nameof(Context.ExampleFails));

        var failed = Assert.Single(messages.OfType<ITestFailed>());
        Assert.Contains("System.InvalidOperationException: outer", failed.Messages[0]);
        Assert.Equal(["cause"], failed.Messages[1..]);
    }

    [Fact]
    public async Task FailingExampleFromMethod_ShowsItsArguments()
    {
        var messages = await Run<Context>(nameof(Context.ExampleFromMethodFails));

        var message = Assert.Single(messages.OfType<ITestFailed>()).Messages[0];
        Assert.Contains("price = Price { Currency = \"EUR\", Amount = 100 }", message);
        Assert.Contains("2 for 100 is too much", message);
    }

    [Fact]
    public async Task Property_IsReportedLikeAFact()
    {
        var messages = await Run<Context>(nameof(Context.HasTrait));

        var starting = Assert.Single(messages.OfType<ITestCaseStarting>());
        Assert.Equal(nameof(Context.HasTrait), starting.TestMethodName);
        Assert.EndsWith("PropertyTestLifecycleTests.cs", starting.SourceFilePath);
        Assert.Equal(["fast"], starting.Traits["speed"]);
        Assert.Single(messages.OfType<ITestCaseFinished>());
        Assert.EndsWith($"{nameof(Context)}.{nameof(Context.HasTrait)}", Assert.Single(messages.OfType<ITestStarting>()).TestDisplayName);
    }

    [Fact]
    public async Task Timeout_StopsTheProperty()
    {
        var messages = await Run<Context>(nameof(Context.TakesTooLong));

        Assert.Equal(FailureCause.Timeout, Assert.Single(messages.OfType<ITestFailed>()).Cause);
    }

    [Fact]
    public async Task DisposableClass_IsDisposed()
    {
        Events.Clear();

        await Run<OnlyDisposable>(nameof(OnlyDisposable.Passes));

        Assert.Equal(Enumerable.Repeat("synchronous dispose", 5), Events);
    }

    [Fact]
    public async Task Example_RunsAroundTheTestInTheOrderOfAFact()
    {
        Events.Clear();

        var messages = await Run<Ordered>(nameof(Ordered.Passes));

        Assert.Single(messages.OfType<ITestPassed>());
        Assert.Equal(["constructor", "before", "test of Ordered sees set", "after", "dispose"], Events);
    }

    [Fact]
    public async Task FailingConstructor_IsNoCounterexample()
    {
        var messages = await Run<BrokenSetup>(nameof(BrokenSetup.NeverRuns));

        Assert.Equal("no database", Assert.Single(Assert.Single(messages.OfType<ITestFailed>()).Messages));
    }

    [Fact]
    public async Task FailingCleanup_FailsTheExample()
    {
        var messages = await Run<BrokenCleanup>(nameof(BrokenCleanup.UsesNumber));

        var message = Assert.Single(messages.OfType<ITestFailed>()).Messages[0];
        Assert.Contains("x = 100", message);
        Assert.Contains("100 was left behind", message);
    }

    [Theory]
    [InlineData(nameof(Skips.InTheTest))]
    [InlineData(nameof(Skips.InAnAsyncTest))]
    [InlineData(nameof(Skips.InASample))]
    public async Task AssertSkip_SkipsTheTest(string method)
    {
        var messages = await Run<Skips>(method);

        Assert.Equal("not here", Assert.Single(messages.OfType<ITestSkipped>()).Reason);
        Assert.Empty(messages.OfType<ITestFailed>());
    }

    [Fact]
    public async Task AssertSkip_WhileShrinking_DoesNotHideTheFailure()
    {
        var messages = await Run<Skips>(nameof(Skips.OnSmallerExample));

        Assert.Contains("10 is too large", Assert.Single(messages.OfType<ITestFailed>()).Messages[0]);
    }

    [Theory]
    [InlineData(nameof(Context.IsExplained), true)]
    [InlineData(nameof(Context.IsNotExplained), false)]
    public async Task ExplainFailures_DecidesWhetherTheMessageHasRemarks(string method, bool isExplained)
    {
        var messages = await Run<Context>(method);

        var message = Assert.Single(messages.OfType<ITestFailed>()).Messages[0];
        Assert.Equal(isExplained, message.Contains("x = 0  // fails from 0 up"));
    }

    [Fact]
    public async Task TwoBugs_ShowsBothInOneMessage()
    {
        var messages = await Run<Context>(nameof(Context.HasTwoBugs));

        var failed = Assert.Single(messages.OfType<ITestFailed>());
        var message = Assert.Single(failed.Messages);
        Assert.StartsWith("Found 2 different failures.", message);
        Assert.Contains("x = -1", message);
        Assert.Contains("x = 101", message);

        // The runner shows the stack trace of the first one.
        Assert.Contains("TwoBugs", message[message.IndexOf("Failure 2 of 2:", StringComparison.Ordinal)..]);
        Assert.Contains("TwoBugs", failed.StackTraces[0]);
    }

    [Fact]
    public async Task ReportMultipleBugsTurnedOff_ShowsOne()
    {
        var messages = await Run<Context>(nameof(Context.ReportsOneBug));

        Assert.StartsWith("Falsifying example found", Assert.Single(messages.OfType<ITestFailed>()).Messages[0]);
    }

    [Fact]
    public async Task KnownBugs_PassAndAreInTheOutput()
    {
        var messages = await Run<Context>(nameof(Context.HasAKnownBug));

        Assert.Contains("known bug \"#1\": skipped", Assert.Single(messages.OfType<ITestPassed>()).Output);
    }

    [Fact]
    public async Task PropertyInAFact_WritesToTheOutput()
    {
        await Property.ForAllEqual(
            Strategy.Integers<int>(),
            static x =>
            {
                Property.KnownBug("#3", true);
                return x;
            },
            static x => x,
            cancellationToken: global::Xunit.TestContext.Current.CancellationToken);

        Assert.Contains("known bug \"#3\": may be fixed", global::Xunit.TestContext.Current.TestOutputHelper!.Output);
    }

    [Fact]
    public async Task ForAllSizes_Passes_WritesSizesAndSeedToTheOutput()
    {
        await Property.ForAllSizes(Strategy.Integers<int>(), static numbers => numbers.ToHashSet(), options: new() { Seed = 42 });

        var output = global::Xunit.TestContext.Current.TestOutputHelper!.Output;
        Assert.Matches(@"Tested sizes from \d+ to [\d,]+\. The time didn't grow faster than Growth\.Linear\.", output);
        Assert.Contains("new GrowthOptions { Seed = 0x2A }", output);
    }

    [Fact]
    public async Task SeveralFailures_SaysWhatTheStackTraceIsFrom()
    {
        var messages = await Run<Context>(nameof(Context.HasTwoBugs));

        Assert.EndsWith("The stack trace below is from failure 1.", Assert.Single(messages.OfType<ITestFailed>()).Messages[0]);
    }

    [Theory]
    [InlineData(nameof(Context.TriesConstants), true)]
    [InlineData(nameof(Context.TriesNoConstants), false)]
    public async Task UseCodeConstants_DecidesWhetherConstantsAreTried(string method, bool isFound)
    {
        var messages = await Run<Context>(method);

        Assert.Equal(isFound, messages.OfType<ITestFailed>().Any(failed => failed.Messages[0].Contains("x = 40961")));
    }

    [Fact]
    public async Task PassingProperty_OutputSaysWhatItTested()
    {
        var messages = await Run<Context>(nameof(Context.HasLabel));

        var output = Assert.Single(messages.OfType<ITestPassed>()).Output;
        Assert.Contains("Tested 101 examples.", output);
        Assert.Contains("  x: below -1000 ", output);
        Assert.Contains("  positive: ", output);
    }

    [Fact]
    public async Task SlowSetUp_SuggestsToRunItOnce()
    {
        var messages = await Run<SlowContext>(nameof(SlowContext.IsFast));

        var output = Assert.Single(messages.OfType<ITestPassed>()).Output;
        Assert.Contains("Setup and cleanup took", output);
        Assert.Contains("each of 20 examples", output);
        Assert.Contains("IClassFixture<T>", output);
    }

    [Fact]
    public async Task SlowTest_IsNotBlamedOnTheSetUp()
    {
        var messages = await Run<Context>(nameof(Context.IsSlow));

        Assert.DoesNotContain("Setup and cleanup", Assert.Single(messages.OfType<ITestPassed>()).Output);
    }

    [Fact]
    public async Task TimeLimitIsUp_WarnsWithTheNameOfTheTest()
    {
        var messages = await Run<Context>(nameof(Context.IsCutShort));

        Assert.StartsWith(
            $"{typeof(Context).FullName}.{nameof(Context.IsCutShort)}: The time limit of 1 s was up after 1 example, so the test stopped early.",
            Assert.Single(Assert.Single(messages.OfType<ITestPassed>()).Warnings!));
    }

    [Fact]
    public async Task RareLabel_FailsTheTest()
    {
        var messages = await Run<Context>(nameof(Context.HasRareLabel));

        Assert.Contains("had the label \"never\"", Assert.Single(messages.OfType<ITestFailed>()).Messages[0]);
    }

    [Fact]
    public async Task FailingProperty_ThrowsThePublicException()
    {
        var messages = await Run<Context>(nameof(Context.IsExplained));

        Assert.Equal(typeof(PropertyFailedException).FullName, Assert.Single(messages.OfType<ITestFailed>()).ExceptionTypes[0]);
    }

    [Fact]
    public async Task ParameterWithoutStrategy_IsNoCounterexample()
    {
        var messages = await Run<Context>(nameof(Context.HasNoStrategy));

        var failed = Assert.Single(messages.OfType<ITestFailed>());
        Assert.Equal(typeof(ConjectureException).FullName, failed.ExceptionTypes[0]);
        Assert.StartsWith("Parameter 'x' has no strategy. [FromMethod(\"Gone\")] needs a method with that name in Context.", failed.Messages[0]);
        Assert.DoesNotContain("example", failed.Messages[0]);
    }

    [Fact]
    public async Task Property_HasATestContext()
    {
        var messages = await Run<Context>(nameof(Context.HasTestContext));

        Assert.Single(messages.OfType<ITestPassed>());
    }

    private static async Task<IReadOnlyList<IMessageSinkMessage>> Run<T>(string methodName)
    {
        CollectingBus bus = new();

        await TestCaseRunner.RunAsync(typeof(T), methodName, bus);

        return bus.Messages;
    }

    private sealed class CollectingBus : IMessageBus
    {
        internal List<IMessageSinkMessage> Messages { get; } = [];

        public bool QueueMessage(IMessageSinkMessage message)
        {
            Messages.Add(message);
            return true;
        }

        public void Dispose() { }
    }
}