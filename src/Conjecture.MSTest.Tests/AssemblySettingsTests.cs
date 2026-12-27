// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;

using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: ConjectureSettings(MaxExamples = 101)]

namespace Conjecture.MSTest.Tests;

/// <summary>Runs a method through the adapter and counts the examples, with the assembly set to 101.</summary>
[TestClass]
public sealed class AssemblySettingsTests
{
    [TestMethod]
    public async Task ValueNotSetOnTest_UsesAssemblySettings()
    {
        Assert.AreEqual(101, await CountExamplesAsync(new() { SaveExamples = false, UseTargeting = false }));
    }

    [TestMethod]
    public async Task ValueSetOnTest_WinsOverAssemblySettings()
    {
        Assert.AreEqual(100, await CountExamplesAsync(new() { MaxExamples = 100, SaveExamples = false, UseTargeting = false }));
    }

    private static async Task<int> CountExamplesAsync(PropertyTestAttribute attribute)
    {
        CountingTestMethod method = new();

        var results = await attribute.ExecuteAsync(method);

        Assert.AreEqual(UnitTestOutcome.Passed, results.Single().Outcome);
        return method.Examples;
    }

    private sealed class CountingTestMethod : ITestMethod
    {
        internal int Examples { get; private set; }

        public string TestMethodName => MethodInfo.Name;

        public string TestClassName => typeof(CountingTestMethod).FullName!;

        public Type ReturnType => MethodInfo.ReturnType;

        public object?[]? Arguments => null;

        public ParameterInfo[] ParameterTypes => MethodInfo.GetParameters();

        public MethodInfo MethodInfo { get; } = typeof(CountingTestMethod).GetMethod(nameof(AnyInt))!;

        public static void AnyInt(int x)
        {
            _ = x;
        }

        public Task<TestResult> InvokeAsync(object?[]? arguments)
        {
            Examples++;
            return Task.FromResult(new TestResult { Outcome = UnitTestOutcome.Passed });
        }

        public Attribute[] GetAllAttributes()
        {
            return [];
        }

        public TAttribute[] GetAttributes<TAttribute>()
            where TAttribute : Attribute
        {
            return [];
        }
    }
}
