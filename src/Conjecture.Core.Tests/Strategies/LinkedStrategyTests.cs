// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class LinkedStrategyTests
{
    private static readonly int[] Parents = [10, 20, 30, 40, 50];

    private static readonly Strategy<List<Employee>> Employees = Strategy.ListsLinkedToEarlier<Employee>(
        static earlier =>
            from id in Strategy.Integers(1, 1000)
            from manager in Strategy.ElementOfOrNull(earlier)
            select new Employee(id, manager),
        distinctBy: static e => e.Id,
        maxSize: 20);

    private sealed record Employee(int Id, Employee? Manager);

    [Fact]
    public void Lists_DistinctBy_HasNoEqualKeys()
    {
        var lists = Strategy.Lists(Strategy.Tuples(Strategy.Integers(0, 30), Strategy.Booleans()), distinctBy: static pair => pair.Item1);

        Assert.All(lists.WithSeed(1).Sample(200), static list => Assert.Equal(list.Count, list.DistinctBy(static pair => pair.Item1).Count()));
    }

    [Fact]
    public void Lists_DistinctBy_RespectsSizes()
    {
        var lists = Strategy.Lists(Strategy.Integers<int>(), distinctBy: static n => n, minSize: 3, maxSize: 5);

        Assert.All(lists.WithSeed(1).Sample(100), static list => Assert.InRange(list.Count, 3, 5));
    }

    [Fact]
    public void Lists_DistinctByNull_AllowsOneNull()
    {
        var lists = Strategy.Lists(Strategy.Constant("a"), distinctBy: static _ => null, minSize: 1);

        Assert.Equal(["a"], lists.WithSeed(1).Sample());
    }

    [Fact]
    public void Lists_TooFewDistinctValues_IsShorterAndReplays()
    {
        // What comes after the list shows whether a replay is still in step.
        var strategy = Strategy.Tuples(
            Strategy.Lists(Strategy.Booleans(), distinctBy: static b => b, minSize: 1),
            Strategy.Integers<int>());

        for (var seed = 0UL; seed < 50; seed++)
        {
            var data = ConjectureData.ForGeneration(new SplittableRandom(seed));
            var drawn = strategy.Generate(data);
            var replayed = strategy.Generate(ConjectureData.ForRecord(data.IRNodes));

            Assert.InRange(drawn.Item1.Count, 1, 2);
            Assert.Equal(drawn.Item1, replayed.Item1);
            Assert.Equal(drawn.Item2, replayed.Item2);
        }
    }

    [Fact]
    public void Lists_TooFewDistinctValuesForMinSize_IsInvalid()
    {
        var lists = Strategy.Lists(Strategy.Booleans(), distinctBy: static b => b, minSize: 3);
        var data = ConjectureData.ForGeneration(new SplittableRandom(1));

        Assert.Throws<UnsatisfiedAssumptionException>(() => lists.Generate(data));
        Assert.Equal(Status.Invalid, data.Status);
    }

    [Fact]
    public void ListsLinkedTo_ItemsBelongToAParent()
    {
        var lists = Strategy.ListsLinkedTo(Parents, static parent => Strategy.Integers(0, 9).Select(n => parent + n));
        var samples = lists.WithSeed(1).Sample(200);

        Assert.All(samples, static list => Assert.All(list, static n => Assert.InRange(n, 10, 59)));
        Assert.Equal(5, samples.SelectMany(static list => list).Select(static n => n / 10).Distinct().Count());
    }

    [Fact]
    public void ListsLinkedTo_SomeParentsHaveAllItems()
    {
        var samples = Strategy.ListsLinkedTo(Parents, Strategy.Constant, minSize: 4, maxSize: 4).WithSeed(1).Sample(1000);

        // It would be 1 in 125 when each item chose for itself.
        Assert.True(samples.Count(static list => list.Distinct().Count() == 1) > 50);
        Assert.Contains(samples, static list => list.Distinct().Count() == 4);
    }

    [Fact]
    public void ListsLinkedTo_WithoutParents_IsEmpty()
    {
        var lists = Strategy.ListsLinkedTo(Array.Empty<int>(), Strategy.Constant);
        var pairs = Strategy.ListsLinkedTo(Parents, Array.Empty<string>(), static (n, s) => Strategy.Constant((n, s)));

        var first = lists.Sample();
        first.Add(1);

        Assert.Empty(lists.Sample());
        Assert.Empty(pairs.Sample());
    }

    [Fact]
    public void ListsLinkedTo_WithoutParentsButMinSize_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(static () => Strategy.ListsLinkedTo(Array.Empty<int>(), Strategy.Constant, minSize: 2));
        var second = Assert.Throws<ArgumentException>(static () => Strategy.ListsLinkedTo(
            Parents, Array.Empty<int>(), static (a, b) => Strategy.Constant(a + b), minSize: 2));

        Assert.Contains("There is nothing to link to, but minSize is 2.", ex.Message);
        Assert.Equal("second", second.ParamName);
    }

    [Fact]
    public void ListsLinkedTo_TwoParents_CanHaveDistinctPairs()
    {
        var lists = Strategy.ListsLinkedTo(
            Parents, ["a", "b"], static (n, s) => Strategy.Constant((Number: n, Text: s)), distinctBy: static pair => pair);
        var samples = lists.WithSeed(1).Sample(200);

        Assert.All(samples, static list => Assert.Equal(list.Count, list.Distinct().Count()));
        Assert.Contains(samples, static list => list.Count == 10);
    }

    [Fact]
    public void ListsLinkedToEarlier_LinksOnlyToEarlierItems()
    {
        var samples = Employees.WithSeed(1).Sample(200);

        Assert.All(samples, static list =>
        {
            for (var i = 0; i < list.Count; i++)
            {
                Assert.True(list[i].Manager is not { } manager || list.IndexOf(manager) < i);
            }
        });
        Assert.Contains(samples, static list => list.Exists(static e => e.Manager?.Manager?.Manager is not null));
        Assert.Contains(samples, static list => list.Count(static e => e.Manager is null) > 1);
    }

    [Fact]
    public void ListsLinkedToEarlier_ItemsKeepTheListTheyGot()
    {
        var lists = Strategy.ListsLinkedToEarlier<IReadOnlyList<object>>(static earlier => Strategy.Constant<IReadOnlyList<object>>(earlier), minSize: 3, maxSize: 3);

        Assert.Equal([0, 1, 2], lists.Sample().Select(static earlier => earlier.Count));
    }

    [Fact]
    public void ElementOfOrNull_ReturnsBoth()
    {
        var samples = Strategy.ElementOfOrNull(["a", "b"]).WithSeed(1).Sample(200);

        Assert.Equal(3, samples.Distinct().Count());
        Assert.InRange(samples.Count(static s => s is null), 5, 50);
        Assert.All(Strategy.ElementOfOrNull(Array.Empty<string>()).Sample(50), Assert.Null);
    }

    [Fact]
    public void ElementOfOrNull_ValueType_ReturnsBoth()
    {
        IReadOnlyList<int> ids = [3, 5];

        var samples = Strategy.ElementOfOrNull(ids).WithSeed(1).Sample(200);

        Assert.Equal([null, 3, 5], samples.Distinct().Order());
        Assert.InRange(samples.Count(static s => s is null), 5, 50);
        Assert.All(Strategy.ElementOfOrNull(new List<int>()).Sample(50), static id => Assert.Null(id));
        Assert.Contains(Strategy.ElementOfOrNull([DayOfWeek.Friday]).WithSeed(1).Sample(20), static day => day == DayOfWeek.Friday);
    }

    [Fact]
    public void WrongArguments_ThrowAtOnce()
    {
        Assert.Throws<ArgumentNullException>(static () => Strategy.Lists(Strategy.Booleans(), distinctBy: null!));
        Assert.Throws<ArgumentNullException>(static () => Strategy.ListsLinkedTo<int, int>(null!, Strategy.Constant));
        Assert.Throws<ArgumentNullException>(static () => Strategy.ListsLinkedTo<int, int>(Parents, null!));
        Assert.Throws<ArgumentNullException>(static () => Strategy.ListsLinkedToEarlier<int>(null!));
        Assert.Throws<ArgumentNullException>(static () => Strategy.ElementOfOrNull<string>(null!));
        Assert.Throws<ArgumentNullException>(static () => Strategy.ElementOfOrNull<int>(null!));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Strategy.ListsLinkedTo(Parents, Strategy.Constant, minSize: -1));
        Assert.ThrowsAny<ArgumentException>(static () => Strategy.ListsLinkedToEarlier<int>(static _ => Strategy.Constant(1), minSize: 2, maxSize: 1));
    }
}
