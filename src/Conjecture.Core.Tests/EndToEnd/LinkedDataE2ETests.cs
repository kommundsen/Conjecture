// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.EndToEnd;

/// <summary>Bugs in code that gets data with links in it. The links have to stay right while the example shrinks.</summary>
public class LinkedDataE2ETests
{
    private static readonly Strategy<Shop> Shops = Strategy.Compose(static ctx =>
    {
        var customers = ctx.Generate(Strategy.Lists(
            Strategy.Tuples(Strategy.Integers(1, 1000), Strategy.Booleans()).Select(static c => new Customer(c.Item1, c.Item2)),
            distinctBy: static c => c.Id));
        var orders = ctx.Generate(Strategy.ListsLinkedTo(
            customers,
            static c => Strategy.Tuples(Strategy.Integers(1, 1000), Strategy.Integers(0, 1000)).Select(o => new Order(o.Item1, c.Id, o.Item2)),
            distinctBy: static o => o.Id));
        return new Shop(customers, orders);
    });

    private static readonly Strategy<List<Employee>> Employees = Strategy.ListsLinkedToEarlier<Employee>(
        static earlier =>
            from id in Strategy.Integers(1, 1000)
            from manager in Strategy.ElementOfOrNull(earlier)
            select new Employee(id, manager?.Id),
        distinctBy: static e => e.Id);

    private sealed record Customer(int Id, bool IsVip);

    private sealed record Order(int Id, int CustomerId, int Total);

    private sealed record Shop(List<Customer> Customers, List<Order> Orders);

    private sealed record Employee(int Id, int? ManagerId);

    [Fact]
    public async Task TwoParentsMatter_OthersAreRemoved()
    {
        await AssertShrinks(
            Shops,
            static shop => shop.Orders.Select(o => shop.Customers.Single(c => c.Id == o.CustomerId)).Where(static c => c.IsVip).Distinct().Count() < 2,
            "Shop { Customers = [Customer { Id = 1, IsVip = true }, Customer { Id = 2, IsVip = true }], "
                + "Orders = [Order { Id = 1, CustomerId = 1, Total = 0 }, Order { Id = 2, CustomerId = 2, Total = 0 }] }");
    }

    [Fact]
    public async Task ParentWithoutItems_IsFound()
    {
        await AssertShrinks(
            Shops,
            static shop => shop.Customers.TrueForAll(c => shop.Orders.Exists(o => o.CustomerId == c.Id)),
            "Shop { Customers = [Customer { Id = 1, IsVip = false }], Orders = [] }");
    }

    [Fact]
    public async Task ChainOfLinks_ShrinksToTheShortest()
    {
        await AssertShrinks(
            Employees,
            static employees => employees.TrueForAll(e => Depth(employees, e) < 3),
            "[Employee { Id = 1, ManagerId = null }, Employee { Id = 2, ManagerId = 1 }, Employee { Id = 3, ManagerId = 2 }]");
    }

    [Fact]
    public async Task SeveralLinksToOneItem_ShrinkToThatItem()
    {
        await AssertShrinks(
            Employees,
            static employees => employees.TrueForAll(e => employees.Count(other => other.ManagerId == e.Id) < 3),
            "[Employee { Id = 1, ManagerId = null }, Employee { Id = 2, ManagerId = 1 }, Employee { Id = 3, ManagerId = 1 }, Employee { Id = 4, ManagerId = 1 }]");
    }

    private static int Depth(List<Employee> employees, Employee employee)
    {
        return employee.ManagerId is { } id ? 1 + Depth(employees, employees.Single(e => e.Id == id)) : 1;
    }

    private static async Task AssertShrinks<T>(Strategy<T> strategy, Func<T, bool> passes, string expected)
    {
        for (var seed = 1UL; seed <= 10; seed++)
        {
            var smallest = "";
            await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                strategy,
                value =>
                {
                    if (!passes(value))
                    {
                        smallest = ValueDisplay.Format(value);
                        Assert.Fail();
                    }
                },
                new() { Seed = seed, ExplainFailures = false }));

            Assert.Equal(expected, smallest);
        }
    }
}
