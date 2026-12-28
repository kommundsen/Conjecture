// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

namespace Conjecture.Core.Tests;

public class ExampleAttributeTests
{
    [Fact]
    public void ExampleAttribute_AllowsMultipleOnMethod()
    {
        var usage = typeof(ExampleAttribute)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .Cast<AttributeUsageAttribute>()
            .Single();

        Assert.True(usage.AllowMultiple);
        Assert.True(usage.ValidOn.HasFlag(AttributeTargets.Method));
    }

    [Fact]
    public void Constructor_TwoInts_ArgumentsStored()
    {
        ExampleAttribute attr = new(1, 2);

        Assert.Equal(new object?[] { 1, 2 }, attr.Arguments);
    }

    [Fact]
    public void Constructor_Null_ArgumentStored()
    {
        ExampleAttribute attr = new((object?)null);

        Assert.Equal(new object?[] { null }, attr.Arguments);
    }

    [Fact]
    public void MultipleAttributes_OnMethod_ArgumentsMatchDeclarationOrder()
    {
        var method = typeof(ExampleAttributeTests)
            .GetMethod(nameof(AnnotatedMethod), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;

        var attrs = method
            .GetCustomAttributes(typeof(ExampleAttribute), inherit: false)
            .Cast<ExampleAttribute>()
            .OrderBy(a => (int)a.Arguments[0]!)
            .ToArray();

        Assert.Equal(new object?[] { 1, 2 }, attrs[0].Arguments);
        Assert.Equal(new object?[] { 3, 4 }, attrs[1].Arguments);
        Assert.Equal(new object?[] { 5, 6 }, attrs[2].Arguments);
    }

    [Example(1, 2)]
    [Example(3, 4)]
    [Example(5, 6)]
    private static void AnnotatedMethod() { }
}