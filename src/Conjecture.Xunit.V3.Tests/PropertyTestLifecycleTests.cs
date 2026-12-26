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
        [Sample(1)]
        public void InASample(int x)
        {
            Assert.SkipWhen(x == 1, "not here");
        }

        [PropertyTest(Seed = 1, UseDatabase = false)]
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

    internal sealed class Context
    {
        [PropertyTest(MaxExamples = 5, Seed = 1)]
        public void HasTestContext(int x)
        {
            Assert.Equal(nameof(HasTestContext), TestContext.Current.TestMethod?.MethodName);
        }
    }
#pragma warning restore xUnit1000, IDE0060

    [Fact]
    public async Task PassingProperty_RunsSetupAndCleanupOnce()
    {
        Events.Clear();

        var messages = await Run<Lifecycle>(nameof(Lifecycle.Passes));

        Assert.Single(messages.OfType<ITestPassed>());
        Assert.Equal(["constructor", "initialize", "dispose after 5 examples"], Events);
    }

    [Fact]
    public async Task FailingProperty_StillCleansUp()
    {
        Events.Clear();

        var messages = await Run<Lifecycle>(nameof(Lifecycle.Fails));

        var failed = Assert.Single(messages.OfType<ITestFailed>());
        Assert.Contains("Falsifying example", failed.Messages[0]);
        Assert.Contains("always", failed.Messages[1]);
        Assert.StartsWith("dispose", Events[^1]);
    }

    [Fact]
    public async Task DisposableClass_IsDisposed()
    {
        Events.Clear();

        await Run<OnlyDisposable>(nameof(OnlyDisposable.Passes));

        Assert.Equal(["synchronous dispose"], Events);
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

    [Fact]
    public async Task Property_HasATestContext()
    {
        var messages = await Run<Context>(nameof(Context.HasTestContext));

        Assert.Single(messages.OfType<ITestPassed>());
    }

    private static async Task<IReadOnlyList<IMessageSinkMessage>> Run<T>(string methodName)
    {
        XunitTestAssembly assembly = new(typeof(T).Assembly);
        XunitTestCollection collection = new(assembly, null, false, "properties");
        XunitTestClass testClass = new(typeof(T), collection);
        XunitTestMethod method = new(testClass, typeof(T).GetMethod(methodName, BindingFlags.Public | BindingFlags.Instance)!, []);
        PropertyTestCase testCase = new(
            method, methodName, methodName, @explicit: false, null, null, null, null, null, null, null, null, null);
        CollectingBus bus = new();
        using CancellationTokenSource cancellation = new();

        await testCase.Run(ExplicitOption.Off, bus, [], new ExceptionAggregator(), cancellation);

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