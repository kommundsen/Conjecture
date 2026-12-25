// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Xunit.V3.Internal;

using Xunit;
using Xunit.Sdk;
using Xunit.v3;

namespace Conjecture.Xunit.V3.Tests;

/// <summary>Runs fixture methods through the adapter and checks that their return value decides the outcome.</summary>
public class PropertyReturnValueTests
{
    [Theory]
    [InlineData(nameof(Fixture.Void))]
    [InlineData(nameof(Fixture.Bool))]
    [InlineData(nameof(Fixture.TaskOfBool))]
    [InlineData(nameof(Fixture.ValueTaskOfBool))]
    [InlineData(nameof(Fixture.ValueTaskThrowsLate))]
    public async Task FalseOrThrowingProperty_FailsAndShrinks(string methodName)
    {
        string? failure = await RunAsync(methodName);

        Assert.Contains("x = 1000", failure);
    }

    [Theory]
    [InlineData(nameof(Fixture.AlwaysTrue))]
    [InlineData(nameof(Fixture.AlwaysTrueAsync))]
    [InlineData(nameof(Fixture.ReturnsNumber))]
    public async Task HoldingProperty_Passes(string methodName)
    {
        string? failure = await RunAsync(methodName);

        Assert.Null(failure);
    }

    [Theory]
    [InlineData(nameof(Fixture.SampleBool))]
    [InlineData(nameof(Fixture.SampleValueTaskOfBool))]
    public async Task SampleReturningFalse_FailsWithTheSample(string methodName)
    {
        string? failure = await RunAsync(methodName);

        Assert.Contains("x = 5000", failure);
    }

    private static async Task<string?> RunAsync(string methodName)
    {
        XunitTestAssembly assembly = new(typeof(Fixture).Assembly);
        XunitTestCollection collection = new(assembly, null, false, "return values");
        XunitTestClass testClass = new(typeof(Fixture), collection);
        XunitTestMethod method = new(testClass, typeof(Fixture).GetMethod(methodName)!, []);
        PropertyAttribute attribute = new() { Seed = 1UL, Database = false };
        IReadOnlyCollection<IXunitTestCase> cases = await new PropertyTestCaseDiscoverer()
            .Discover(null!, method, attribute);
        CapturingMessageBus bus = new();
        using CancellationTokenSource cancellation = new();

        await ((PropertyTestCase)cases.Single()).Run(ExplicitOption.Off, bus, [], ExceptionAggregator.Create(), cancellation);

        return bus.Failure;
    }

    private sealed class CapturingMessageBus : IMessageBus
    {
        public string? Failure { get; private set; }

        public bool QueueMessage(IMessageSinkMessage message)
        {
            if (message is ITestFailed failed)
            {
                Failure = string.Join(Environment.NewLine, failed.Messages);
            }

            return true;
        }

        public void Dispose() { }
    }

    private sealed class Fixture
    {
        public void Void(int x)
        {
            if (x >= 1000)
            {
                throw new InvalidOperationException("too large");
            }
        }

        public bool Bool(int x)
        {
            return x < 1000;
        }

        public Task<bool> TaskOfBool(int x)
        {
            return Task.FromResult(x < 1000);
        }

        public async ValueTask<bool> ValueTaskOfBool(int x)
        {
            await Task.Yield();
            return x < 1000;
        }

        public async ValueTask<int> ValueTaskThrowsLate(int x)
        {
            await Task.Yield();
            return x < 1000 ? x : throw new InvalidOperationException("too large");
        }

        public bool AlwaysTrue(int x)
        {
            return x == x + 0;
        }

        public async Task<bool> AlwaysTrueAsync(int x)
        {
            await Task.Yield();
            return x == x + 0;
        }

        public async Task<int> ReturnsNumber(int x)
        {
            await Task.Yield();
            return x;
        }

        [Sample(5000)]
        public bool SampleBool(int x)
        {
            return x != 5000;
        }

        [Sample(5000)]
        public async ValueTask<bool> SampleValueTaskOfBool(int x)
        {
            await Task.Yield();
            return x != 5000;
        }
    }
}