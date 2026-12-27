// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class ExampleMethodTests
{
    private sealed record Order(string Id, decimal Total);

    private static class Broken
    {
        internal static readonly Order Value = Read();

        private static Order Read()
        {
            throw new FormatException("bad order");
        }
    }

    private static readonly Order Small = new("A1", 1);
    private static readonly Order Large = new("B2", 1000);

    private static IEnumerable<Order> Orders()
    {
        return [Small, Large];
    }

    private static IEnumerable<Order?> OptionalOrders()
    {
        yield return null;
        yield return Small;
    }

    private static List<int> Numbers()
    {
        return [1];
    }

    private static (Order, int)[] Pairs()
    {
        return [(Small, 1), (Large, 2)];
    }

    private static IEnumerable<(int, int, int, int, int, int, int, int, Order)> Nine()
    {
        return [(1, 2, 3, 4, 5, 6, 7, 8, Small)];
    }

    private static IEnumerable<object[]> Rows()
    {
        return [[Small, 1]];
    }

    private static IEnumerable<Order> None()
    {
        return [];
    }

    private static IEnumerable<Order> Null()
    {
        return null!;
    }

    private static IEnumerable<Order> Throws()
    {
        yield return Small;
        throw new FormatException("no more orders");
    }

    private static IEnumerable<Order> ThrowsInStaticField()
    {
        return [Broken.Value];
    }

#pragma warning disable IDE0060, CA1822
    private IEnumerable<Order> Instance()
    {
        return [];
    }

    private static IEnumerable<Order> WithParameter(int count)
    {
        return [];
    }

    [ExamplesFromMethod(nameof(Orders))]
    private static void OneRecord(Order order) { }

    [ExamplesFromMethod(nameof(OptionalOrders))]
    private static void OneOptional(Order? order) { }

    [ExamplesFromMethod(nameof(Numbers))]
    private static void OneNullable(int? number) { }

    [ExamplesFromMethod(nameof(Pairs))]
    private static void Several(Order order, int? count) { }

    [ExamplesFromMethod(nameof(Pairs))]
    private static void OneTuple((Order Order, int Count) pair) { }

    [ExamplesFromMethod(nameof(Nine))]
    private static void NineParameters(int a, int b, int c, int d, int e, int f, int g, int h, Order order) { }

    [Example(null)]
    [ExamplesFromMethod(nameof(Orders))]
    [Example(null)]
    [ExamplesFromMethod(nameof(OptionalOrders))]
    private static void Mixed(Order? order) { }

#pragma warning disable CON116
    [ExamplesFromMethod("Missing")]
    private static void MissingMethod(Order order) { }

    [ExamplesFromMethod(nameof(Instance))]
    private static void InstanceMethod(Order order) { }

    [ExamplesFromMethod(nameof(WithParameter))]
    private static void MethodWithParameter(Order order) { }

    [ExamplesFromMethod(nameof(Numbers))]
    private static void WrongType(Order order) { }

    [ExamplesFromMethod(nameof(Numbers))]
    private static void WiderType(long number) { }

    [ExamplesFromMethod(nameof(Pairs))]
    private static void WrongOrder(int count, Order order) { }

    [ExamplesFromMethod(nameof(Rows))]
    private static void ObjectArrays(Order order, int count) { }

    [ExamplesFromMethod(nameof(Numbers))]
    private static void NoParameters() { }
#pragma warning restore CON116

    [ExamplesFromMethod(nameof(None))]
    private static void NoExamples(Order order) { }

    [ExamplesFromMethod(nameof(Null))]
    private static void NullExamples(Order order) { }

    [ExamplesFromMethod(nameof(Throws))]
    private static void ThrowingMethod(Order order) { }

    [ExamplesFromMethod(nameof(ThrowsInStaticField))]
    private static void ThrowingField(Order order) { }
#pragma warning restore IDE0060, CA1822

    [Fact]
    public void GetExamples_OneParameter_GivesEachValue()
    {
        Assert.Equal([[Small], [Large]], Get(nameof(OneRecord)));
        Assert.Equal([[null], [Small]], Get(nameof(OneOptional)));
        Assert.Equal([[1]], Get(nameof(OneNullable)));
    }

    [Fact]
    public void GetExamples_SeveralParameters_GivesThePartsOfEachTuple()
    {
        Assert.Equal([[Small, 1], [Large, 2]], Get(nameof(Several)));
        Assert.Equal([[1, 2, 3, 4, 5, 6, 7, 8, Small]], Get(nameof(NineParameters)));
    }

    [Fact]
    public void GetExamples_OneParameterThatIsATuple_KeepsTheTuple()
    {
        Assert.Equal([[(Small, 1)], [(Large, 2)]], Get(nameof(OneTuple)));
    }

    [Fact]
    public void GetExamples_MixedWithExample_KeepsTheOrderOfTheCode()
    {
        Assert.Equal([[null], [Small], [Large], [null], [null], [Small]], Get(nameof(Mixed)));
    }

    [Theory]
    [InlineData(nameof(MissingMethod), "[ExamplesFromMethod(\"Missing\")] needs a method with that name in ExampleMethodTests.")]
    [InlineData(nameof(InstanceMethod), "[ExamplesFromMethod(\"Instance\")] needs a static method.")]
    [InlineData(nameof(MethodWithParameter), "[ExamplesFromMethod(\"WithParameter\")] needs a method without parameters.")]
    [InlineData(nameof(WrongType), "[ExamplesFromMethod(\"Numbers\")] gives List<int>, but the property needs IEnumerable<Order>.")]
    [InlineData(nameof(WiderType), "[ExamplesFromMethod(\"Numbers\")] gives List<int>, but the property needs IEnumerable<long>.")]
    [InlineData(nameof(WrongOrder), "[ExamplesFromMethod(\"Pairs\")] gives (Order, int)[], but the property needs IEnumerable<(int count, Order order)>.")]
    [InlineData(nameof(ObjectArrays), "[ExamplesFromMethod(\"Rows\")] gives IEnumerable<object[]>, but the property needs IEnumerable<(Order order, int count)>.")]
    [InlineData(nameof(NoParameters), "[ExamplesFromMethod(\"Numbers\")] gives List<int>, but the property needs parameters.")]
    [InlineData(nameof(NoExamples), "[ExamplesFromMethod(\"None\")] gives no examples.")]
    [InlineData(nameof(NullExamples), "[ExamplesFromMethod(\"Null\")] gives null instead of examples.")]
    [InlineData(nameof(ThrowingMethod), "[ExamplesFromMethod(\"Throws\")] failed. no more orders")]
    [InlineData(nameof(ThrowingField), "[ExamplesFromMethod(\"ThrowsInStaticField\")] failed. bad order")]
    public void GetExamples_MethodThatDoesNotWork_SaysWhy(string property, string message)
    {
        Assert.Equal(message, Assert.Throws<ConjectureException>(() => Get(property)).Message);
    }

    private static List<object?[]> Get(string property)
    {
        return AttributeValue.GetExamples(typeof(ExampleMethodTests).GetMethod(property, BindingFlags.NonPublic | BindingFlags.Static)!);
    }
}