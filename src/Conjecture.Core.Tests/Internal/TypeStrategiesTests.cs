// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Net;
using System.Numerics;
using System.Text;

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
            var sizes = Generate(TypeStrategies.For(type), 1000).Select(static value => ((System.Collections.ICollection)value!).Count).ToList();

            Assert.Equal(0, sizes.Min());
            Assert.Equal(100, sizes.Max());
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
        public void For_UnionThatNeverEnds_Throws()
        {
            Assert.Throws<NotSupportedException>(() => TypeStrategies.For(typeof(Endless)));
        }

        private static List<object?> Generate(IGeneratableStrategy strategy, int count)
        {
            SplittableRandom random = new(1UL);
            return [.. Enumerable.Range(0, count).Select(_ => strategy.GenerateBoxed(ConjectureData.ForGeneration(random.Split())))];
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
        private readonly struct Endless
        {
            public Endless(List<Endless> value) { Value = value; }

            public object? Value { get; }
        }
    }
}

namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
    internal sealed class UnionAttribute : Attribute;
}