# How to test JSON round trips

What you write with `System.Text.Json` should be the same when you read it back. One property finds converters that drop a field, get-only properties that stay empty, and numbers that lose digits.

## Test that a type survives

```csharp
public enum OrderStatus { New, Paid, Shipped }

[GenerateStrategy]
public partial record Order(Guid Id, string Customer, decimal Total, DateTimeOffset Placed, OrderStatus Status, string? Note);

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
[GenerateStrategy]
public partial record Basket(Guid Id, List<string> Items);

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

## Test every type of a hierarchy

Mark the base type and each derived type with `[GenerateStrategy]`, and the test gets all of them:

```csharp
[GenerateStrategy]
[JsonDerivedType(typeof(Card), "card")]
[JsonDerivedType(typeof(Invoice), "invoice")]
public abstract partial record Payment;

[GenerateStrategy]
public partial record Card(string Number) : Payment;

[GenerateStrategy]
public partial record Invoice(int DaysToPay) : Payment;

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

- [How to use source generators](use-source-generators.md)
- [How to use sealed hierarchy strategies](use-sealed-hierarchy-strategies.md)
