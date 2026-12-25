// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Xunit;
using Xunit.Sdk;
using Xunit.v3;

[assembly: ConjectureSettings(MaxExamples = 101)]

namespace Conjecture.Xunit.V3.Tests;

/// <summary>Runs fixture methods through the adapter and counts the examples, with the assembly set to 101.</summary>
public class AssemblySettingsTests
{
    [Fact]
    public async Task ValueNotSetOnTest_UsesAssemblySettings()
    {
        Assert.Equal(101, await CountExamplesAsync(nameof(Fixture.NotSet)));
    }

    [Fact]
    public async Task ValueSetOnTest_WinsOverAssemblySettings()
    {
        Assert.Equal(100, await CountExamplesAsync(nameof(Fixture.SetToDefault)));
    }

    private static async Task<int> CountExamplesAsync(string methodName)
    {
        XunitTestAssembly assembly = new(typeof(Fixture).Assembly);
        XunitTestCollection collection = new(assembly, null, false, "assembly settings");
        XunitTestClass testClass = new(typeof(Fixture), collection);
        var methodInfo = typeof(Fixture).GetMethod(methodName)!;
        XunitTestMethod method = new(testClass, methodInfo, []);
        var cases = await new PropertyTestCaseDiscoverer()
            .Discover(null!, method, methodInfo.GetCustomAttribute<PropertyTestAttribute>()!);
        using CancellationTokenSource cancellation = new();
        Fixture.Examples.Value = [];

        var summary = await ((PropertyTestCase)cases.Single())
            .Run(ExplicitOption.Off, new IgnoringMessageBus(), [], ExceptionAggregator.Create(), cancellation);

        Assert.Equal(0, summary.Failed);
        return Fixture.Examples.Value.Count;
    }

    private sealed class IgnoringMessageBus : IMessageBus
    {
        public bool QueueMessage(IMessageSinkMessage message)
        {
            return true;
        }

        public void Dispose() { }
    }

#pragma warning disable xUnit1000 // Not public, so that xUnit doesn't run these itself
    private sealed class Fixture
#pragma warning restore xUnit1000
    {
        internal static AsyncLocal<List<int>> Examples { get; } = new();

        [PropertyTest(UseDatabase = false, UseTargeting = false)]
        public void NotSet(int x)
        {
            Examples.Value!.Add(x);
        }

        [PropertyTest(MaxExamples = 100, UseDatabase = false, UseTargeting = false)]
        public void SetToDefault(int x)
        {
            Examples.Value!.Add(x);
        }
    }
}
