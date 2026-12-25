// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture.Core;
using Conjecture.Xunit.Internal;

using Xunit.Abstractions;
using Xunit.Sdk;

namespace Conjecture.Xunit.Tests;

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
        TestAssembly assembly = new(Reflector.Wrap(typeof(Fixture).Assembly));
        TestCollection collection = new(assembly, null, "return values");
        TestClass testClass = new(collection, Reflector.Wrap(typeof(Fixture)));
        TestMethod method = new(testClass, Reflector.Wrap(typeof(Fixture).GetMethod(methodName)!));
        global::Xunit.Sdk.NullMessageSink sink = new();
        PropertyTestCase testCase = new(
            sink,
            TestMethodDisplay.ClassAndMethod,
            TestMethodDisplayOptions.None,
            method,
            maxExamples: 100,
            seed: 1UL,
            database: false,
            maxStrategyRejections: 5,
            deadlineMs: 0,
            targeting: true,
            targetingProportion: 0.5,
            exportReproOnFailure: false,
            reproOutputPath: ".conjecture/repros/");
        CapturingMessageBus bus = new();
        using CancellationTokenSource cancellation = new();

        await testCase.RunAsync(sink, bus, [], new ExceptionAggregator(), cancellation);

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