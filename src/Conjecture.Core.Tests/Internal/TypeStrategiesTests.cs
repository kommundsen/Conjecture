// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal
{
    public sealed class TypeStrategiesTests
    {
        [Theory]
        [InlineData(typeof(char))]
        [InlineData(typeof(decimal))]
        [InlineData(typeof(Guid))]
        [InlineData(typeof(DateTime))]
        [InlineData(typeof(Rune))]
        [InlineData(typeof(nint))]
        [InlineData(typeof(Int128))]
        [InlineData(typeof(BigInteger))]
        [InlineData(typeof(TimeZoneInfo))]
        [InlineData(typeof(DayOfWeek))]
        [InlineData(typeof(Version))]
        [InlineData(typeof(Uri))]
        [InlineData(typeof(IPAddress))]
        [InlineData(typeof(long[]))]
        [InlineData(typeof(int[][]))]
        [InlineData(typeof(List<string>))]
        [InlineData(typeof(List<List<int>>))]
        [InlineData(typeof(IList<int>))]
        [InlineData(typeof(ICollection<int>))]
        [InlineData(typeof(IEnumerable<int>))]
        [InlineData(typeof(IReadOnlyList<int>))]
        [InlineData(typeof(IReadOnlyCollection<int>))]
        [InlineData(typeof(HashSet<int>))]
        [InlineData(typeof(ISet<int>))]
        [InlineData(typeof(IReadOnlySet<int>))]
        [InlineData(typeof(Dictionary<string, int>))]
        [InlineData(typeof(IDictionary<string, int>))]
        [InlineData(typeof(IReadOnlyDictionary<string, List<int>>))]
        [InlineData(typeof(ImmutableArray<int>))]
        [InlineData(typeof(ImmutableList<int>))]
        [InlineData(typeof(KeyValuePair<string, List<int>>))]
        [InlineData(typeof(JsonElement))]
        [InlineData(typeof(JsonDocument))]
        [InlineData(typeof(JsonNode))]
        [InlineData(typeof(JsonValue))]
        [InlineData(typeof(JsonArray))]
        [InlineData(typeof(JsonObject))]
        [InlineData(typeof(FrozenDictionary<string, SortedSet<int>>))]
        [InlineData(typeof((int, string)))]
        [InlineData(typeof((int A, List<(int, bool)> B)))]
        [InlineData(typeof((int, int, int, int, int, int, int, int, string)))]
        [InlineData(typeof(DayOfWeek[]))]
        [InlineData(typeof(List<int?>))]
        [InlineData(typeof(Result))]
        [InlineData(typeof(List<Result>))]
        public void For_SupportedType_GeneratesThatType(Type type)
        {
            var strategy = TypeStrategies.For(type);

            Assert.IsAssignableFrom(typeof(Strategy<>).MakeGenericType(type), strategy);
            var values = Generate(strategy, 30);
            Assert.All(values, value => Assert.IsAssignableFrom(type, value));
            Assert.True(values.Distinct().Count() > 1);
        }

        [Theory]
        [InlineData(typeof(int[]))]
        [InlineData(typeof(byte[]))]
        [InlineData(typeof(string[]))]
        [InlineData(typeof(DateOnly[]))]
        [InlineData(typeof(List<int>))]
        public void For_AnyCollection_HasUpTo100Items(Type type)
        {
            var sizes = Generate(TypeStrategies.For(type), 1000).Select(static value => ((ICollection)value!).Count).ToList();

            Assert.Equal(0, sizes.Min());
            Assert.Equal(100, sizes.Max());
        }

        [Theory]
        [MemberData(nameof(CollectionsOfInt))]
        public void OfSize_EveryCollection_HasThatManyItems(Type type)
        {
            var values = Generate(TypeStrategies.OfSize(type, 2, 4)!, 200);

            Assert.All(values, value => Assert.IsAssignableFrom(type, value));
            Assert.Equal([2, 3, 4], values.Select(static value => (CollectionTypes.ArrayOf(value!) ?? (IEnumerable)value!).Cast<object>().Count()).Distinct().Order());
        }

        public static TheoryData<Type> CollectionsOfInt()
        {
            return
            [
                .. CollectionTypes.Lists.Concat(CollectionTypes.Sets).Concat(CollectionTypes.SortedSets).Select(static type => type.MakeGenericType(typeof(int))),
                .. CollectionTypes.Dictionaries.Concat(CollectionTypes.SortedDictionaries).Select(static type => type.MakeGenericType(typeof(int), typeof(string))),
            ];
        }

        [Theory]
        [InlineData(typeof(SortedSet<Level>))]
        [InlineData(typeof(ImmutableSortedSet<Level>))]
        [InlineData(typeof(SortedDictionary<Level, int>))]
        [InlineData(typeof(SortedList<Level, int>))]
        [InlineData(typeof(ImmutableSortedDictionary<Level, int>))]
        public void OfSize_ItemsThatCompareAsEqual_CountOnce(Type type)
        {
            var values = Generate(TypeStrategies.OfSize(type, 3, 3)!, 50);

            Assert.All(values, static value => Assert.Equal(3, ((ICollection)value!).Count));
        }

        [Theory]
        [InlineData(typeof(SortedSet<Uri>), "'System.Uri' has no order")]
        [InlineData(typeof(SortedDictionary<int[], int>), "'System.Int32[]' has no order")]
        [InlineData(typeof(ImmutableSortedSet<(int, Index)>), "has no order")]
        public void For_SortedCollectionOfItemsWithoutOrder_SaysWhy(Type type, string reason)
        {
            var ex = Assert.Throws<NotSupportedException>(() => TypeStrategies.For(type));

            Assert.Contains($"'{type}'", ex.Message);
            Assert.Contains(reason, ex.Message);
        }

        [Theory]
        [InlineData(typeof(SortedSet<int?>))]
        [InlineData(typeof(SortedSet<(DayOfWeek, string)>))]
        [InlineData(typeof(SortedSet<Version>))]
        public void For_SortedCollectionOfItemsWithOrder_GeneratesValues(Type type)
        {
            Assert.Contains(Generate(TypeStrategies.For(type), 50), static value => ((ICollection)value!).Count > 1);
        }

        [Fact]
        public void For_Json_HasEveryKindOfValue()
        {
            var elements = Generate(TypeStrategies.For(typeof(JsonElement)), 500).Cast<JsonElement>().ToList();

            Assert.Equal(
                [JsonValueKind.Object, JsonValueKind.Array, JsonValueKind.String, JsonValueKind.Number, JsonValueKind.True, JsonValueKind.False, JsonValueKind.Null],
                elements.Select(static element => element.ValueKind).Distinct().Order());
            Assert.Equal(4, elements.Max(Depth));

            static int Depth(JsonElement element)
            {
                return element.ValueKind switch
                {
                    JsonValueKind.Array => 1 + element.EnumerateArray().Select(Depth).DefaultIfEmpty().Max(),
                    JsonValueKind.Object => 1 + element.EnumerateObject().Select(static member => Depth(member.Value)).DefaultIfEmpty().Max(),
                    _ => 1,
                };
            }
        }

        [Fact]
        public async Task For_Json_ShrinksToTheSmallestValue()
        {
            var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                Strategy.For<JsonObject>(), static json => !json.Any(static member => member.Value is JsonArray { Count: > 0 }), new() { SaveExamples = false, Seed = 1 }));

            Assert.Contains("""{"":[null]}""", ex.Message);
        }

        [Fact]
        public async Task For_Queue_ShrinksToTheSmallestValue()
        {
            var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                Strategy.For<Queue<int>>(), static queue => queue.Count < 3 || queue.Dequeue() < 5, new() { SaveExamples = false, Seed = 1 }));

            Assert.Contains("[5, 0, 0]", ex.Message);
        }

        [Fact]
        public void For_BigInteger_GoesOutsideOfEveryOtherInteger()
        {
            var values = Generate(TypeStrategies.For(typeof(BigInteger)), 200).Cast<BigInteger>().ToList();

            Assert.Contains(values, static value => value > UInt128.MaxValue);
            Assert.Contains(values, static value => value < Int128.MinValue);
            Assert.Contains(values, static value => value >= -2 && value <= 2);
        }

        [Fact]
        public void For_Nullable_GivesNullAndValues()
        {
            var values = Generate(TypeStrategies.For(typeof(decimal?)), 200);

            Assert.Contains(null, values);
            Assert.Contains(values, value => value is decimal);
        }

        [Theory]
        [InlineData(typeof(object))]
        [InlineData(typeof(TimeProvider))]
        [InlineData(typeof(IComparable))]
        [InlineData(typeof(int[,]))]
        public void For_UnsupportedType_NamesIt(Type type)
        {
            var ex = Assert.Throws<NotSupportedException>(() => TypeStrategies.For(type));

            Assert.Contains($"'{type}'", ex.Message);
        }

        [Fact]
        public void For_UnsupportedElementType_NamesTheElementType()
        {
            var ex = Assert.Throws<NotSupportedException>(() => TypeStrategies.For(typeof(Dictionary<string, List<TimeProvider>>)));

            Assert.Contains("'System.TimeProvider'", ex.Message);
        }

        [Fact]
        public void StrategyFor_WithoutProvider_GeneratesValues()
        {
            Assert.IsType<int>(Assert.Single(Generate(Strategy.For<int>(), 1)));
            Assert.IsType<(Guid, decimal)[]>(Assert.Single(Generate(Strategy.For<(Guid, decimal)[]>(), 1)));
        }

        [Fact]
        public void For_Union_GivesEveryCase()
        {
            var values = Generate(TypeStrategies.For(typeof(Result)), 50).Cast<Result>().ToList();

            Assert.Contains(values, value => value.Value is int);
            Assert.Contains(values, value => value.Value is string);
        }

        [Fact]
        public async Task For_Union_ShrinksToTheFirstCase()
        {
            var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                Strategy.For<List<Result>>(), list => list.Count < 2, new() { SaveExamples = false, Seed = 1 }));

            Assert.Contains("0", ex.Message);
            Assert.DoesNotContain("\"", ex.Message);
        }

        [Fact]
        public void For_RecursiveUnion_Ends()
        {
            var values = Generate(TypeStrategies.For(typeof(Tree)), 200).Cast<Tree>().ToList();

            Assert.Contains(values, tree => Depth(tree) == 0);
            Assert.Contains(values, tree => Depth(tree) > 1);
            Assert.All(values, tree => Assert.InRange(Depth(tree), 0, 5));

            static int Depth(Tree tree)
            {
                return tree.Value is (Tree left, Tree right) ? 1 + Math.Max(Depth(left), Depth(right)) : 0;
            }
        }

        [Fact]
        public async Task For_RecursiveUnion_ShrinksToTheLevelThatFails()
        {
            for (var seed = 1UL; seed <= 40; seed++)
            {
                var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                    Strategy.For<Tree>().Select(Text),
                    static text => !text.Contains("(1, 0)", StringComparison.Ordinal),
                    new() { SaveExamples = false, Seed = seed, MaxExamples = 5_000 },
                    TestContext.Current.CancellationToken));

                Assert.Contains("\"(1, 0)\"", ex.Message);
            }

            static string Text(Tree tree)
            {
                return tree.Value is (Tree left, Tree right) ? $"({Text(left)}, {Text(right)})" : $"{tree.Value}";
            }
        }

        [Fact]
        public void For_UnionThatNeverEnds_Throws()
        {
            Assert.Throws<NotSupportedException>(() => TypeStrategies.For(typeof(Endless)));
        }

        private static List<object?> Generate(IGeneratableStrategy strategy, int count)
        {
            SplittableRandom random = new(1UL);
            return [.. Enumerable.Range(0, count).Select(_ => strategy.GenerateBoxed(ConjectureData.ForGeneration(random.Split())))];
        }

        /// <summary>Two levels with the same number are not equal, but none comes before the other.</summary>
        private sealed class Level(int number) : IComparable<Level>
        {
            private int Number => number;

            public int CompareTo(Level? other)
            {
                return other is null ? 1 : number.CompareTo(other.Number);
            }
        }

        [GenerateStrategy]
        private sealed class LevelStrategyProvider : IStrategyProvider<Level>
        {
            public Strategy<Level> Create()
            {
                return Strategy.Integers(1, 4).Select(static number => new Level(number));
            }
        }

        // What the compiler makes of `union Result(int, string)`, `union Tree(int, (Tree, Tree))` and `union Endless(List<Endless>)`.
        [System.Runtime.CompilerServices.Union]
        private readonly struct Result
        {
            public Result(int value) { Value = value; }

            public Result(string value) { Value = value; }

            public object? Value { get; }
        }

        [System.Runtime.CompilerServices.Union]
        private readonly struct Tree
        {
            public Tree(int value) { Value = value; }

            public Tree((Tree, Tree) value) { Value = value; }

            public object? Value { get; }
        }

        [System.Runtime.CompilerServices.Union]
        private readonly struct Endless(List<TypeStrategiesTests.Endless> value)
        {
            public object? Value { get; } = value;
        }
    }
}

namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
    internal sealed class UnionAttribute : Attribute;
}