# How to generate linked data

Orders belong to a customer, order lines to an order and a product, and employees to a manager. When you generate each list on its own, almost no order has the id of a customer that exists. This page shows how to generate data in which the links are right.

## Customers with orders

Generate the customers first, and then the orders from them, in `Strategy.Compose`:

```csharp
public record Customer(int Id, string Name);
public record Order(int Id, int CustomerId, decimal Total);
public record Shop(List<Customer> Customers, List<Order> Orders);

public static class TestData
{
    private static readonly Strategy<int> Ids = Strategy.Integers<int>(1, 1000);

    private static readonly Strategy<Customer> Customers =
        from id in Ids
        from name in Strategy.Strings(1, 20)
        select new Customer(id, name);

    public static Strategy<Shop> Shops() => Strategy.Compose(ctx =>
    {
        var customers = ctx.Generate(Strategy.Lists(Customers, distinctBy: c => c.Id));

        var orders = ctx.Generate(Strategy.ListsLinkedTo(
            customers,
            customer =>
                from id in Ids
                from total in Strategy.Decimals(0, 1000, scale: 2)
                select new Order(id, customer.Id, total),
            distinctBy: o => o.Id));

        return new Shop(customers, orders);
    });
}
```

- **`distinctBy`** says what no two items may have in common, here the id.
- **`ListsLinkedTo`** calls your function with the customer that an order belongs to. Some customers get many orders and others none.
- **Without customers there are no orders.** So the examples also have an empty shop, and customers without orders. If the code never gets an empty shop, use `minSize: 1` for the customers.

Use it in a test with `[FromMethod]`:

```csharp
public class ReportTests
{
    [PropertyTest]
    public bool Every_customer_is_in_the_report([FromMethod(nameof(Shops))] Shop shop) =>
        Report.Create(shop).Rows.Count == shop.Customers.Count;

    private static Strategy<Shop> Shops() => TestData.Shops();
}
```

A report that joins customers with orders leaves out customers without orders. The test finds that, and shrinks the shop to one customer:

```text
shop = Shop { Customers = [Customer { Id = 1, Name = " " }], Orders = [] }
```

Shrinking removes customers and orders that don't matter, and the orders that are left keep their customer.

## With `[GenerateStrategy]`

When the type has a generated strategy, only replace the link:

```csharp
[GenerateStrategy]
public partial record Invoice(Guid Id, int CustomerId, decimal Total);

public static Strategy<List<Invoice>> InvoicesOf(List<Customer> customers) =>
    Strategy.ListsLinkedTo(customers, customer =>
        Strategy.For<Invoice>(c => c.Override(i => i.CustomerId, Strategy.Constant(customer.Id))));
```

## Links to two lists

An order line belongs to an order and a product. Pass both lists. To allow each pair only once, like a primary key of two columns, return a tuple from `distinctBy`:

```csharp
public record Product(int Id);
public record OrderLine(int OrderId, int ProductId, int Quantity);

public static Strategy<List<OrderLine>> LinesOf(List<Order> orders, List<Product> products) =>
    Strategy.ListsLinkedTo(
        orders,
        products,
        (order, product) =>
            from quantity in Strategy.Integers<int>(1, 100)
            select new OrderLine(order.Id, product.Id, quantity),
        distinctBy: line => (line.OrderId, line.ProductId));
```

The same works for many-to-many links, such as students and courses.

## Links that can be missing

`Strategy.ElementOfOrNull` picks an item, or `null` for about 10% of the values. For an empty list it is always `null`, where `Strategy.ElementOf` throws. Here, an order can have a coupon:

```csharp
public record Coupon(int Id);
public record Purchase(int CustomerId, int? CouponId);

public static Strategy<List<Purchase>> PurchasesOf(List<Customer> customers, List<Coupon> coupons) =>
    Strategy.ListsLinkedTo(customers, customer =>
        from coupon in Strategy.ElementOfOrNull(coupons)
        select new Purchase(customer.Id, coupon?.Id));
```

It takes a list of ids too, and then gives an `int?`.

## Links in the same list

Employees have a manager, who is an employee too. `ListsLinkedToEarlier` gives your function the items that were made before, so the links never form a circle:

```csharp
public record Employee(int Id, int? ManagerId);

public static Strategy<List<Employee>> Employees() =>
    Strategy.ListsLinkedToEarlier<Employee>(
        earlier =>
            from id in Strategy.Integers<int>(1, 1000)
            from manager in Strategy.ElementOfOrNull(earlier)
            select new Employee(id, manager?.Id),
        distinctBy: e => e.Id);
```

An employee always comes after their manager in the list. When the order must not matter to the code, put the finished list in another order with `Strategy.Permutations`.

For one employee at the top, let only the first one have no manager:

```csharp
public static Strategy<List<Employee>> Organization() =>
    Strategy.ListsLinkedToEarlier<Employee>(
        earlier =>
            from id in Strategy.Integers<int>(1, 1000)
            from managerId in earlier.Count == 0
                ? Strategy.Constant<int?>(null)
                : Strategy.ElementOf(earlier).Select(e => (int?)e.Id)
            select new Employee(id, managerId),
        distinctBy: e => e.Id);
```

## Links that form a circle

To also get circles, such as projects that depend on each other, make all items first and the links after that:

```csharp
public class Project(int id)
{
    public int Id { get; } = id;
    public List<Project> DependsOn { get; } = [];
}

public static Strategy<List<Project>> Projects() => Strategy.Compose(ctx =>
{
    var projects = ctx.Generate(Strategy.Lists(
        Strategy.Integers<int>(1, 1000).Select(id => new Project(id)), distinctBy: p => p.Id, maxSize: 10));

    var links = ctx.Generate(Strategy.ListsLinkedTo(
        projects, projects, (from, to) => Strategy.Constant((From: from, To: to)), distinctBy: link => link, maxSize: 20));
    foreach (var (from, to) in links)
    {
        from.DependsOn.Add(to);
    }

    return projects;
});
```

A project can also depend on itself. If that can't happen, leave out these links with `if (from != to)`.

## Objects that refer to each other

With Entity Framework, an order often has its customer, and the customer has its orders. Set both while you generate:

```csharp
public class Client(int id)
{
    public int Id { get; } = id;
    public List<Booking> Bookings { get; } = [];
}

public class Booking(Client client, int nights)
{
    public Client Client { get; } = client;
    public int Nights { get; } = nights;
}

public static Strategy<List<Client>> Clients() => Strategy.Compose(ctx =>
{
    var clients = ctx.Generate(Strategy.Lists(
        Strategy.Integers<int>(1, 1000).Select(id => new Client(id)), distinctBy: c => c.Id));

    var bookings = ctx.Generate(Strategy.ListsLinkedTo(
        clients, client => Strategy.Integers<int>(1, 30).Select(nights => new Booking(client, nights))));
    foreach (var booking in bookings)
    {
        booking.Client.Bookings.Add(booking);
    }

    return clients;
});
```

A failure shows an object that contains itself only once, with `…` for the second time:

```text
[Client { Id = 1, Bookings = [Booking { Client = Client { … }, Nights = 1 }] }]
```

> [!WARNING]
> Use classes for objects that refer to each other, and not records. The `ToString`, `Equals` and `GetHashCode` of a record go through all of its members, so they never end when the record contains itself, and the test process crashes.
