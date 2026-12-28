# Tutorial 3: Custom Strategies

This tutorial covers the different ways to provide custom strategies for `[PropertyTest]` test parameters.

## Automatic Resolution

By default, Conjecture resolves strategies from parameter types. This works for:

- Numbers, `bool`, `char` and `string`
- Dates and times, `Guid`, `Uri`, `Version` and a few more types of .NET
- Enums
- Lists, arrays, sets, dictionaries and tuples of these
- Nullable value types, such as `int?`

[Supported types](../reference/generate-for.md#supported-types) has the full list.

Your own records, classes and structs work too, if they are made of these types:

```csharp
public record Point(double X, double Y);

[PropertyTest]
public void Moving_a_point_there_and_back_changes_nothing(Point point)
{
    Point moved = point with { X = -point.X };

    Assert.Equal(point, moved with { X = -moved.X });
}
```

You need a custom strategy when a type has rules that its values must follow, such as an email address or a positive amount.

## Option 1: `IStrategyProvider<T>` with `[From<T>]`

Create a class that implements `IStrategyProvider<T>`:

```csharp
public class EmailAddress : IStrategyProvider<string>
{
    public Strategy<string> Create() =>
        from local in Strategy.Strings(minLength: 1, maxLength: 20)
        from domain in Strategy.ElementOf(new[] { "example.com", "test.org", "mail.net" })
        select $"{local}@{domain}";
}
```

Apply it to a parameter:

```csharp
[PropertyTest]
public bool Emails_contain_at_sign([From<EmailAddress>] string email)
{
    return email.Contains('@');
}
```

### Providers for Your Own Types

For domain types, write the provider in the test project:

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

## Option 2: `[FromMethod]` — Static Factory Methods

If you prefer keeping the strategy close to the test, use a static factory method:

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

The method must be `static`, return `Strategy<T>`, and be defined on the test class.

## Option 3: `[DefaultStrategy]`

With `[DefaultStrategy]` on a provider, all tests use it, without an attribute on the parameters. Inside it, `Strategy.For` makes the parts that have no rules:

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

See [How to generate values of your own types](../how-to/use-source-generators.md) for details.

## Composing Providers

Providers can use other strategies internally:

```csharp
public class NonEmptyListOfMoney : IStrategyProvider<List<Money>>
{
    public Strategy<List<Money>> Create() =>
        Strategy.Lists(new MoneyStrategy().Create(), minSize: 1, maxSize: 20);
}
```

## When to Use What

| Approach | Best for |
|---|---|
| Automatic resolution | Built-in types, collections, and your own types without rules |
| `[From<T>]` with `IStrategyProvider<T>` | Reusable strategies shared across tests |
| `[FromMethod]` | One-off strategies specific to a test class |
| `[DefaultStrategy]` on a provider | Your own types with rules that hold in all tests |

## Next

[Tutorial 4: Shrinking Explained](04-shrinking-explained.md) — understand how Conjecture minimizes counterexamples.
