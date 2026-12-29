# Tutorial 3: Custom Strategies

## When you don't need a custom strategy

Conjecture can generate many .NET types, such as numbers, strings, dates, enums and collections. [Supported types](../reference/generate-for.md#supported-types) has the full list. Your own records, classes and structs work too:

```csharp
public record Point(double X, double Y);

[PropertyTest]
public void Moving_a_point_there_and_back_changes_nothing(Point point)
{
    Point moved = point with { X = -point.X };

    Assert.Equal(point, moved with { X = -moved.X });
}
```

Write a strategy when the values must follow a rule, such as an email address or a positive amount.

## `[From<T>]`: a class with a strategy

```csharp
public class EmailAddress : IStrategyProvider<string>
{
    public Strategy<string> Create() =>
        from local in Strategy.Strings(minLength: 1, maxLength: 20)
        from domain in Strategy.ElementOf(new[] { "example.com", "test.org", "mail.net" })
        select $"{local}@{domain}";
}
```

Name the class at the parameter:

```csharp
[PropertyTest]
public bool Emails_contain_at_sign([From<EmailAddress>] string email)
{
    return email.Contains('@');
}
```

It works the same way for your own types:

```csharp
public record Money(decimal Amount, string Currency);

public class MoneyStrategy : IStrategyProvider<Money>
{
    public Strategy<Money> Create() =>
        from amount in Strategy.Integers<int>(0, 100_000).Select(x => (decimal)x / 100)
        from currency in Strategy.ElementOf(new[] { "USD", "EUR", "GBP", "NOK" })
        select new Money(amount, currency);
}

[PropertyTest]
public bool Money_amount_is_non_negative([From<MoneyStrategy>] Money money)
{
    return money.Amount >= 0;
}
```

A provider can use another one:

```csharp
public class NonEmptyListOfMoney : IStrategyProvider<List<Money>>
{
    public Strategy<List<Money>> Create() =>
        Strategy.Lists(new MoneyStrategy().Create(), minSize: 1, maxSize: 20);
}
```

## `[FromMethod]`: a method in the test class

```csharp
public class PaymentTests
{
    static Strategy<Money> PositiveMoney() =>
        from amount in Strategy.Integers<int>(1, 100_000).Select(x => (decimal)x / 100)
        from currency in Strategy.ElementOf(new[] { "USD", "EUR" })
        select new Money(amount, currency);

    [PropertyTest]
    public bool Payment_preserves_currency([FromMethod(nameof(PositiveMoney))] Money money)
    {
        var payment = new Payment(money);
        return payment.Amount.Currency == money.Currency;
    }
}
```

The method must be `static`, have no parameters and return `Strategy<T>`.

## `[DefaultStrategy]`: for all tests

With `[DefaultStrategy]` on a provider, all tests use it. Inside it, `Strategy.For` generates the parts that have no rules:

```csharp
public record Product(Guid Id, string Name, decimal Price);

[DefaultStrategy]
public class Products : IStrategyProvider<Product>
{
    public Strategy<Product> Create() => Strategy.For<Product>(product => product
        .Override(x => x.Price, Strategy.Decimals(0.01m, 9_999m)));
}

[PropertyTest]
public void Every_product_costs_something(List<Product> products)
{
    Assert.All(products, product => Assert.True(product.Price > 0));
}
```

See [How to generate values of your own types](../how-to/use-source-generators.md).

## Which one to use

| Use | For |
|---|---|
| Nothing | Types without rules |
| `[FromMethod]` | One test class |
| `[From<T>]` | Several test classes |
| `[DefaultStrategy]` | Rules for your own type that hold in all tests |

## Next

[Tutorial 4: Shrinking Explained](04-shrinking-explained.md)
