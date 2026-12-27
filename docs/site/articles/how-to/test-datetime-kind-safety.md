# How to test DateTime.Kind safety

`DateTime.Kind` says how to read a value: as UTC, as local time, or unknown. Many serializers and database libraries change it or lose it. `==` ignores the kind, so an ordinary test doesn't notice.

## Generate all three kinds

`.WithKinds()` pairs each `DateTime` with its kind, and picks `Utc`, `Local` and `Unspecified` equally often:

```csharp
using System.Globalization;
using Conjecture;

public class TimestampTests
{
    private static Strategy<(DateTime Value, DateTimeKind Kind)> Timestamps()
    {
        return Strategy.DateTimes().WithKinds();
    }

    [PropertyTest]
    public void Timestamp_KeepsItsKind([FromMethod(nameof(Timestamps))] (DateTime Value, DateTimeKind Kind) timestamp)
    {
        var text = timestamp.Value.ToString("s", CultureInfo.InvariantCulture);

        var copy = DateTime.Parse(text, CultureInfo.InvariantCulture);

        Assert.Equal(timestamp.Kind, copy.Kind);
    }
}
```

This test fails, because the format `s` doesn't write the kind. The format `O` does, if you also parse with `DateTimeStyles.RoundtripKind`. Replace the two lines in the middle with your own serializer or repository.

A failure shrinks toward `Utc` and the earliest date. When the message shows another kind, UTC values work and that kind doesn't.

To test one kind only, change the values instead of filtering them:

```csharp
Strategy<DateTime> unspecified = Strategy.DateTimes()
    .Select(value => DateTime.SpecifyKind(value, DateTimeKind.Unspecified));
```

## See also

- [Reference: Time strategies](../reference/time-strategies.md)
- [Explanation: Why time bugs are disproportionately dangerous](../explanation/time-bugs.md)
