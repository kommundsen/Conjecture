// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Core.Internal;
using Conjecture.TestingPlatform.Internal;

using Microsoft.Testing.Platform.Extensions.Messages;
using Microsoft.Testing.Platform.Messages;
using Microsoft.Testing.Platform.TestHost;

namespace Conjecture.TestingPlatform.Tests;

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
        PropertyTestFramework framework = new(
            new EmptyServiceProvider(),
            [typeof(Fixture).Assembly],
            static type => type == typeof(Fixture));
        CapturingMessageBus bus = new();

        await framework.RunAsync(bus, new SessionUid("return values"));

        string uid = TestCaseHelper.ComputeTestId(typeof(Fixture).GetMethod(methodName)!);
        TestNode node = bus.Nodes.Last(n => n.Uid.Value == uid);
        FailedTestNodeStateProperty? failed = node.Properties.SingleOrDefault<FailedTestNodeStateProperty>();
        return failed is null ? null : failed.Explanation ?? string.Empty;
    }

    private sealed class CapturingMessageBus : IMessageBus
    {
        public List<TestNode> Nodes { get; } = [];

        public Task PublishAsync(IDataProducer dataProducer, IData data)
        {
            if (data is TestNodeUpdateMessage message)
            {
                Nodes.Add(message.TestNode);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType)
        {
            return null;
        }
    }

    private static class Fixture
    {
        [PropertyAttribute(Seed = 1UL, Database = false)]
        public static void Void(int x)
        {
            if (x >= 1000)
            {
                throw new InvalidOperationException("too large");
            }
        }

        [PropertyAttribute(Seed = 1UL, Database = false)]
        public static bool Bool(int x)
        {
            return x < 1000;
        }

        [PropertyAttribute(Seed = 1UL, Database = false)]
        public static Task<bool> TaskOfBool(int x)
        {
            return Task.FromResult(x < 1000);
        }

        [PropertyAttribute(Seed = 1UL, Database = false)]
        public static async ValueTask<bool> ValueTaskOfBool(int x)
        {
            await Task.Yield();
            return x < 1000;
        }

        [PropertyAttribute(Seed = 1UL, Database = false)]
        public static async ValueTask<int> ValueTaskThrowsLate(int x)
        {
            await Task.Yield();
            return x < 1000 ? x : throw new InvalidOperationException("too large");
        }

        [PropertyAttribute(Seed = 1UL, Database = false)]
        public static bool AlwaysTrue(int x)
        {
            return x == x + 0;
        }

        [PropertyAttribute(Seed = 1UL, Database = false)]
        public static async Task<bool> AlwaysTrueAsync(int x)
        {
            await Task.Yield();
            return x == x + 0;
        }

        [PropertyAttribute(Seed = 1UL, Database = false)]
        public static async Task<int> ReturnsNumber(int x)
        {
            await Task.Yield();
            return x;
        }

        [PropertyAttribute(Seed = 1UL, Database = false)]
        [Sample(5000)]
        public static bool SampleBool(int x)
        {
            return x != 5000;
        }

        [PropertyAttribute(Seed = 1UL, Database = false)]
        [Sample(5000)]
        public static async ValueTask<bool> SampleValueTaskOfBool(int x)
        {
            await Task.Yield();
            return x != 5000;
        }
    }
}