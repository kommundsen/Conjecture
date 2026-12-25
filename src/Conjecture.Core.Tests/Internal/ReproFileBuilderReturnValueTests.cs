// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core.Internal;

using Xunit;

namespace Conjecture.Core.Tests.Internal;

public class ReproFileBuilderReturnValueTests
{
    private static string Build(Type returnType, TestFramework framework)
    {
        ReproContext context = new(
            "MyTests",
            "MyProperty",
            TestCaseHelper.IsAsyncReturnType(returnType),
            [("x", 1000, typeof(int))],
            1UL,
            1,
            1,
            framework,
            DateTimeOffset.UnixEpoch,
            TestCaseHelper.ReturnsBool(returnType));

        return ReproFileBuilder.Build(context);
    }

    [Theory]
    [InlineData(typeof(bool), "    Assert.True(new MyTests().MyProperty(x));")]
    [InlineData(typeof(Task<bool>), "    Assert.True(await new MyTests().MyProperty(x));")]
    [InlineData(typeof(ValueTask<bool>), "    Assert.True(await new MyTests().MyProperty(x));")]
    public void Build_PropertyReturnsBool_AssertsTheResult(Type returnType, string expected)
    {
        Assert.Contains(expected, Build(returnType, TestFramework.Xunit));
    }

    [Theory]
    [InlineData(typeof(void), "    new MyTests().MyProperty(x);")]
    [InlineData(typeof(Task), "    await new MyTests().MyProperty(x);")]
    [InlineData(typeof(Task<int>), "    await new MyTests().MyProperty(x);")]
    public void Build_PropertyReturnsNoBool_OnlyCallsIt(Type returnType, string expected)
    {
        string source = Build(returnType, TestFramework.Xunit);

        Assert.Contains(expected, source);
        Assert.DoesNotContain("Assert", source);
    }

    [Theory]
    [InlineData((int)TestFramework.NUnit, "    Assert.That(new MyTests().MyProperty(x), Is.True);")]
    [InlineData((int)TestFramework.MSTest, "    Assert.IsTrue(new MyTests().MyProperty(x));")]
    public void Build_PropertyReturnsBool_UsesTheAssertionOfTheFramework(int framework, string expected)
    {
        Assert.Contains(expected, Build(typeof(bool), (TestFramework)framework));
    }
}
