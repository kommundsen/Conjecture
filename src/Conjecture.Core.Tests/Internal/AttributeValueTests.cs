// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Numerics;
using System.Reflection;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class AttributeValueTests
{
    private enum Color { Red, Green }

    /// <summary>A type that isn't built in, but knows how to read itself.</summary>
    public readonly record struct Celsius(int Degrees) : IParsable<Celsius>
    {
        public static Celsius Parse(string s, IFormatProvider? provider)
        {
            return new(int.Parse(s, provider));
        }

        public static bool TryParse(string? s, IFormatProvider? provider, out Celsius result)
        {
            throw new NotSupportedException();
        }
    }

    private sealed record Order(int Id);

#pragma warning disable IDE0060
    [Example(9.99, 5, "79228162514264337593543950335", 7)]
    private static void Numbers(decimal money, decimal whole, decimal large, BigInteger big) { }

    [Example("2026-02-28", "2026-02-28T12:00:00Z", "2026-02-28T12:00:00", "23:59", "1.02:00:00")]
    private static void Times(DateOnly day, DateTime moment, DateTimeOffset offset, TimeOnly time, TimeSpan span) { }

    [Example("https://example.com/a", "6f9619ff-8b86-d011-b42d-00c04fc964ff", "21", "3")]
    private static void Parsed(Uri uri, Guid guid, Celsius? celsius, int number) { }

    [Example(new[] { 1, 2 }, new[] { 0.5, 1.0 }, new[] { "2026-01-01" }, new[] { 1, 1, 2 }, new[] { 1 }, new object?[] { 1, null })]
    private static void Collections(List<int> list, IReadOnlyList<decimal> money, DateOnly[] days, ISet<int> set, ImmutableArray<int> immutable, IEnumerable<int?> nullable) { }

    [Example(1, 1, 'a', Color.Green, 1, 0.1f)]
    private static void AsBefore(long wide, int? nullable, int letter, Color color, Color number, double exact) { }

    [Example(null)]
    private static void OneNull(string? text) { }

    [Example("a", "b")]
    private static void TwoTexts(List<string> texts) { }

    [Example(new[] { "a", "b" })]
    private static void ArrayOfTexts(string[] texts) { }

    [Example(new[] { "2026-01-01" })]
    private static void ArrayOfDates(List<DateOnly> days) { }

    [Example(new[] { 1, 2 }, new[] { 1, 2 }, new[] { 2, 1, 2 }, new[] { "a" }, new[] { 1, 2 })]
    private static void OtherCollections(Queue<int> queue, ConcurrentStack<int> stack, SortedSet<int> sorted, FrozenSet<string> frozen, ReadOnlyMemory<byte> memory) { }

    [Example]
    private static void NoTexts(string[] texts) { }

    [Example(new[] { 1, 2 })]
    private static void ArrayAsObject(object value) { }

    [Example(1)]
    private static void TooFew(int x, int y) { }

    [Example(1, 2, 3)]
    private static void TooMany(int x, int y) { }

    [Example("abc")]
    private static void NotANumber(int x) { }

    [Example(300)]
    private static void TooLarge(byte x) { }

    [Example(1.5)]
    private static void NotWhole(int x) { }

    [Example(null)]
    private static void NullNumber(int x) { }

    [Example(1)]
    private static void Record(Order order) { }

    [Example("2026-02-30")]
    private static void NoSuchDay(DateOnly day) { }
#pragma warning restore IDE0060

    [Fact]
    public void GetExamples_Numbers_KeepsTheExactValue()
    {
        Assert.Equal([9.99m, 5m, decimal.MaxValue, new BigInteger(7)], Get(nameof(Numbers)));
    }

    [Fact]
    public void GetExamples_Times_AreTheSameOnEveryMachine()
    {
        var arguments = Get(nameof(Times));

        Assert.Equal(new DateOnly(2026, 2, 28), arguments[0]);
        Assert.Equal(new DateTime(2026, 2, 28, 12, 0, 0, DateTimeKind.Utc), arguments[1]);
        Assert.Equal(DateTimeKind.Utc, ((DateTime)arguments[1]!).Kind);
        Assert.Equal(new DateTimeOffset(2026, 2, 28, 12, 0, 0, TimeSpan.Zero), arguments[2]);
        Assert.Equal(new TimeOnly(23, 59), arguments[3]);
        Assert.Equal(new TimeSpan(1, 2, 0, 0), arguments[4]);
    }

    [Fact]
    public void GetExamples_TextForATypeWithParse_ParsesIt()
    {
        Assert.Equal([new Uri("https://example.com/a"), new Guid("6f9619ff-8b86-d011-b42d-00c04fc964ff"), new Celsius(21), 3], Get(nameof(Parsed)));
    }

    [Fact]
    public void GetExamples_ArrayForACollection_ConvertsTheItems()
    {
        var arguments = Get(nameof(Collections));

        Assert.Equal([1, 2], Assert.IsType<List<int>>(arguments[0]));
        Assert.Equal([0.5m, 1m], Assert.IsType<IReadOnlyList<decimal>>(arguments[1], exactMatch: false));
        Assert.Equal([new DateOnly(2026, 1, 1)], Assert.IsType<DateOnly[]>(arguments[2]));
        Assert.Equal([1, 2], Assert.IsType<ISet<int>>(arguments[3], exactMatch: false).Order());
        Assert.Equal([1], Assert.IsType<ImmutableArray<int>>(arguments[4]));
        Assert.Equal([1, null], Assert.IsType<IEnumerable<int?>>(arguments[5], exactMatch: false));
    }

    [Fact]
    public void GetExamples_ArrayForAnotherCollection_ConvertsTheItems()
    {
        var arguments = Get(nameof(OtherCollections));

        Assert.Equal([1, 2], Assert.IsType<Queue<int>>(arguments[0]));
        Assert.Equal([2, 1], Assert.IsType<ConcurrentStack<int>>(arguments[1]));
        Assert.Equal([1, 2], Assert.IsType<SortedSet<int>>(arguments[2]));
        Assert.Equal(["a"], Assert.IsType<FrozenSet<string>>(arguments[3], exactMatch: false));
        Assert.Equal([1, 2], Assert.IsType<ReadOnlyMemory<byte>>(arguments[4]).ToArray());
    }

    [Fact]
    public void GetExamples_TypesThatReflectionWidens_StillWork()
    {
        Assert.Equal([1L, 1, 97, Color.Green, Color.Green, (double)0.1f], Get(nameof(AsBefore)));
    }

    [Fact]
    public void GetExamples_Null_IsOneArgument()
    {
        Assert.Equal([null], Get(nameof(OneNull)));
    }

    [Fact]
    public void GetExamples_ItemsForOneCollection_AreTheCollection()
    {
        Assert.Equal(["a", "b"], Assert.IsType<List<string>>(Assert.Single(Get(nameof(TwoTexts)))));
        Assert.Equal(["a", "b"], Assert.IsType<string[]>(Assert.Single(Get(nameof(ArrayOfTexts)))));
        Assert.Equal([new(2026, 1, 1)], Assert.IsType<List<DateOnly>>(Assert.Single(Get(nameof(ArrayOfDates)))));
        Assert.Empty(Assert.IsType<string[]>(Assert.Single(Get(nameof(NoTexts)))));
        Assert.Equal([1, 2], Assert.IsType<int[]>(Assert.Single(Get(nameof(ArrayAsObject)))));
    }

    [Theory]
    [InlineData(nameof(TooFew), "[Example] has 1 argument, but the property has 2 parameters.")]
    [InlineData(nameof(TooMany), "[Example] has 3 arguments, but the property has 2 parameters.")]
    [InlineData(nameof(NotANumber), "[Example] has \"abc\" for parameter 'x', which can't be made into int.")]
    [InlineData(nameof(TooLarge), "[Example] has 300 for parameter 'x', which can't be made into byte.")]
    [InlineData(nameof(NotWhole), "[Example] has 1.5 for parameter 'x', which can't be made into int.")]
    [InlineData(nameof(NullNumber), "[Example] has null for parameter 'x', which can't be made into int. It can't be null.")]
    [InlineData(nameof(Record), "[Example] has 1 for parameter 'order', which can't be made into Order. It is int.")]
    [InlineData(nameof(NoSuchDay), "[Example] has \"2026-02-30\" for parameter 'day', which can't be made into DateOnly.")]
    public void GetExamples_DoesNotFit_SaysWhy(string method, string message)
    {
        var ex = Assert.Throws<ConjectureException>(() => Get(method));

        Assert.StartsWith(message, ex.Message);
    }

    private static object?[] Get(string method)
    {
        return Assert.Single(AttributeValue.GetExamples(typeof(AttributeValueTests).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!));
    }
}