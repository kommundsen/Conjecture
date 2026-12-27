// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using Xunit;

#pragma warning disable IDE0060 // Properties must have a parameter.

namespace Conjecture.Core.Tests.Internal;

public class ReproFileBuilderReturnValueTests
{
    [Theory]
    [InlineData(nameof(Fixture.Bool), "        Assert.True(new Fixture().Bool(x));")]
    [InlineData(nameof(Fixture.TaskOfBool), "        Assert.True(await new Fixture().TaskOfBool(x));")]
    [InlineData(nameof(Fixture.ValueTaskOfBool), "        Assert.True(await new Fixture().ValueTaskOfBool(x));")]
    public void Build_PropertyReturnsBool_AssertsTheResult(string method, string expected)
    {
        Assert.Contains(expected, Build(method, TestFramework.Xunit));
    }

    [Theory]
    [InlineData(nameof(Fixture.Void), "        new Fixture().Void(x);")]
    [InlineData(nameof(Fixture.Static), "        Fixture.Static(x);")]
    [InlineData(nameof(Fixture.Task), "        await new Fixture().Task(x);")]
    [InlineData(nameof(Fixture.TaskOfInt), "        await new Fixture().TaskOfInt(x);")]
    public void Build_PropertyReturnsNoBool_OnlyCallsIt(string method, string expected)
    {
        var source = Build(method, TestFramework.Xunit);

        Assert.Contains(expected, source);
        Assert.DoesNotContain("Assert", source);
    }

    [Theory]
    [InlineData((int)TestFramework.NUnit, "        Assert.That(new Fixture().Bool(x), Is.True);")]
    [InlineData((int)TestFramework.MSTest, "        Assert.IsTrue(new Fixture().Bool(x));")]
    public void Build_PropertyReturnsBool_UsesTheAssertionOfTheFramework(int framework, string expected)
    {
        Assert.Contains(expected, Build(nameof(Fixture.Bool), (TestFramework)framework));
    }

    private static string Build(string method, TestFramework framework)
    {
        return ReproFileBuilder.Build(new(
            typeof(Fixture), typeof(Fixture).GetMethod(method)!, [1000], 1UL, framework, DateTimeOffset.UnixEpoch));
    }

    private sealed class Fixture
    {
        public static void Static(int x)
        {
        }

        public void Void(int x)
        {
        }

        public bool Bool(int x)
        {
            return x > 0;
        }

        public Task Task(int x)
        {
            return System.Threading.Tasks.Task.CompletedTask;
        }

        public Task<int> TaskOfInt(int x)
        {
            return System.Threading.Tasks.Task.FromResult(x);
        }

        public Task<bool> TaskOfBool(int x)
        {
            return System.Threading.Tasks.Task.FromResult(false);
        }

        public ValueTask<bool> ValueTaskOfBool(int x)
        {
            return new(false);
        }
    }
}
