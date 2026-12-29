# How to test JSON round trips

What you write with `System.Text.Json` should be the same when you read it back. One property finds converters that drop a field, get-only properties that stay empty, and numbers that lose digits.

## Test that a type survives

```csharp
public enum OrderStatus { New, Paid, Shipped }

public record Order(Guid Id, string Customer, decimal Total, DateTimeOffset Placed, OrderStatus Status, string? Note);

public class OrderJsonTests
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [PropertyTest]
    public void Order_SurvivesARoundTrip(Order order)
    {
        var json = JsonSerializer.Serialize(order, Options);

        Assert.Equal(order, JsonSerializer.Deserialize<Order>(json, Options));
    }
}
```

Use the same `JsonSerializerOptions` as your application, because most surprises are in there.

A record with a list or an array is never equal to its copy, because records compare collections by reference. Compare the JSON instead:

```csharp
public record Basket(Guid Id, List<string> Items);

public class BasketJsonTests
{
    [PropertyTest]
    public void Basket_GivesTheSameJsonAfterARoundTrip(Basket basket)
    {
        var json = JsonSerializer.Serialize(basket);

        var copy = JsonSerializer.Deserialize<Basket>(json)!;

        Assert.Equal(basket.Items, copy.Items);
        Assert.Equal(json, JsonSerializer.Serialize(copy));
    }
}
```

Keep the assertion on `Items`. A property that is never written gives the same JSON twice, so comparing only the JSON doesn't notice that it is lost.

## Limit numbers that JSON doesn't have

A `double` or `float` can be infinite or `NaN`, and JSON has no way to write those. `System.Text.Json` throws an `ArgumentException` for them, so a type with such a property fails its first test:

```text
measurement = Measurement { Sensor = "", Celsius = Infinity }
```

If your code never gets such values, leave them out for all tests:

```csharp
public record Measurement(string Sensor, double Celsius);

[DefaultStrategy]
public class Measurements : IStrategyProvider<Measurement>
{
    public Strategy<Measurement> Create() => Strategy.For<Measurement>(measurement => measurement
        .Override(x => x.Celsius, Strategy.Doubles(-1e6, 1e6)));
}
```

If it does, set `NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals` in the options of your application. The numbers are then written as texts, such as `"NaN"`.

## Test every type of a hierarchy

A test with the base type gets all types that inherit from it:

```csharp
[JsonDerivedType(typeof(Card), "card")]
[JsonDerivedType(typeof(Invoice), "invoice")]
public abstract record Payment;

public record Card(string Number) : Payment;

public record Invoice(int DaysToPay) : Payment;

public class PaymentJsonTests
{
    [PropertyTest]
    public void Payment_KeepsItsType(Payment payment)
    {
        var json = JsonSerializer.Serialize(payment);

        Assert.Equal(payment, JsonSerializer.Deserialize<Payment>(json));
    }
}
```

The test fails when someone adds a derived type and forgets its `[JsonDerivedType]`.

## Test a converter with wrong input

A converter should reject bad JSON with a `JsonException`, which ASP.NET Core turns into a 400 response. Any other exception becomes a 500.

```csharp
public sealed class PercentageConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        return reader.TokenType == JsonTokenType.String
            && reader.GetString() is [.. var number, '%']
            && decimal.TryParse(number, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
                ? value
                : throw new JsonException("Expected a percentage, such as \"12.5%\".");
    }

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(string.Create(CultureInfo.InvariantCulture, $"{value}%"));
    }
}

public class PercentageConverterTests
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new PercentageConverter() } };

    [PropertyTest]
    public void Percentage_SurvivesARoundTrip(decimal value)
    {
        Assert.Equal(value, JsonSerializer.Deserialize<decimal>(JsonSerializer.Serialize(value, Options), Options));
    }

    [Fact]
    public Task Percentage_WrongInput_ThrowsJsonException()
    {
        var json = Strategy.OneOf(
            Strategy.Strings().Select(text => JsonSerializer.Serialize(text)),
            Strategy.Integers<int>().Select(number => JsonSerializer.Serialize(number)),
            Strategy.ElementOf(["null", "true", "{}", "[]", "\"%\""]));

        return Property.ForAll(json, text =>
        {
            try
            {
                JsonSerializer.Deserialize<decimal>(text, Options);
            }
            catch (JsonException)
            {
            }
        });
    }
}
```

## See also

- [How to generate values of your own types](use-source-generators.md)
- [How to generate each type of a hierarchy](use-sealed-hierarchy-strategies.md)
