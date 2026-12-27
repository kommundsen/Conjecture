// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture.Internal;

using Xunit.Sdk;
using Xunit.v3;

namespace Conjecture.Xunit.V3.Tests;

/// <summary>Runs one property of a fixture class through the adapter, the way xUnit does.</summary>
internal static class TestCaseRunner
{
    internal static async Task<RunSummary> RunAsync(Type fixture, string methodName, IMessageBus bus)
    {
        XunitTestAssembly assembly = new(fixture.Assembly, null, null, null, null, null, null);
        XunitTestCollection collection = new(assembly, null, false, "fixtures");
        XunitTestClass testClass = new(fixture, collection);
        var methodInfo = fixture.GetMethod(methodName)!;
        XunitTestMethod method = new(testClass, methodInfo, []);
        var cases = await new PropertyTestCaseDiscoverer()
            .Discover(new DefaultOptions(), method, methodInfo.GetCustomAttribute<PropertyTestAttribute>()!);
        using CancellationTokenSource cancellation = new();
        await using var scheduler = ExecutionScheduler.CreateUnlimited();
        await using FixtureMappingManager fixtures = new("Test Method");

        return await ((PropertyTestCase)cases.Single()).Run(
            ExplicitOption.Off, bus, [], ExceptionAggregator.Create(), cancellation, ParallelMode.Collections, scheduler, fixtures);
    }

    private sealed class DefaultOptions : ITestFrameworkDiscoveryOptions
    {
        public TValue? GetValue<TValue>(string name)
        {
            return default;
        }

        public void SetValue<TValue>(string name, TValue value)
        {
            throw new NotSupportedException();
        }

        public string ToJson()
        {
            throw new NotSupportedException();
        }
    }
}
