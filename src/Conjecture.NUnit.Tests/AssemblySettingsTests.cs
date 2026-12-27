// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Commands;


[assembly: ConjectureSettings(MaxExamples = 101)]

namespace Conjecture.NUnit.Tests;

/// <summary>Runs a fixture method through the adapter and counts the examples, with the assembly set to 101.</summary>
[TestFixture]
public class AssemblySettingsTests
{
    [Test]
    public void ValueNotSetOnTest_UsesAssemblySettings()
    {
        Assert.That(CountExamples(new() { SaveExamples = false, UseTargeting = false }), Is.EqualTo(101));
    }

    [Test]
    public void ValueSetOnTest_WinsOverAssemblySettings()
    {
        Assert.That(CountExamples(new() { MaxExamples = 100, SaveExamples = false, UseTargeting = false }), Is.EqualTo(100));
    }

    private static int CountExamples(PropertyTestAttribute attribute)
    {
        Fixture fixture = new();
        MethodWrapper method = new(typeof(Fixture), nameof(Fixture.Count));
        var test = ((ITestBuilder)attribute).BuildFrom(method, null).Single();
        using TestExecutionContext.IsolatedContext isolated = new();
        var context = TestExecutionContext.CurrentContext;
        context.CurrentTest = test;
        context.CurrentResult = test.MakeTestResult();
        context.TestObject = fixture;

        var wrapper = (ICommandWrapper)attribute;
        var result = wrapper.Wrap(wrapper.Wrap(new EmptyTestCommand(test))).Execute(context);

        Assert.That(result.ResultState, Is.EqualTo(ResultState.Success));
        return fixture.Examples.Count;
    }

    private sealed class Fixture
    {
        internal List<int> Examples { get; } = [];

        public void Count(int x)
        {
            Examples.Add(x);
        }
    }
}
