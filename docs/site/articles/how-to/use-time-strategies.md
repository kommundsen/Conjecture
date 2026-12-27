# How to test time-dependent code

Generate time values near the moments where bugs hide, and clocks that your test controls.

## Generate dates near a boundary

Put the strategy in a static method, and name it with `[FromMethod]`:

```csharp
using System.Globalization;
using Conjecture;

public class InvoiceNumberTests
{
    private static Strategy<DateTimeOffset> AroundMidnight()
    {
        return Strategy.DateTimeOffsets().NearMidnight();
    }

    [PropertyTest]
    public void InvoiceNumber_StartsWithTheDate([FromMethod(nameof(AroundMidnight))] DateTimeOffset created)
    {
        var number = $"{created:yyyyMMdd}-0001";

        Assert.Equal(created.Date, DateTime.ParseExact(number[..8], "yyyyMMdd", CultureInfo.InvariantCulture));
    }
}
```

| Method | Generates |
|---|---|
| `.NearMidnight()` | Within 30 minutes of midnight UTC |
| `.NearLeapDay()` | Within a day of 29 February |
| `.NearEpoch()` | Near 1 January 1970, 19 January 2038, and the first and last date |
| `.NearDstTransition(zone?)` | Within an hour of a change to or from daylight saving time |

> [!IMPORTANT]
> Don't call `Sample()` in a property. It picks its own random values, which Conjecture doesn't know about: a seed doesn't repeat them, and a failure doesn't get smaller. The build warns about it with [CON118](../reference/analyzers.md#con118-sample-or-stream-inside-a-property). Use a parameter, or [`Property.ForAll`](property-test-network-code.md#property-test-a-url-parser).

## Create clocks

The clock strategies work with any clock type. You pass a function that creates a clock from its start. The examples use `FakeTimeProvider` from Microsoft:

```bash
dotnet add package Microsoft.Extensions.TimeProvider.Testing
```

This property gets a clock and five steps to move it by:

```csharp
using Conjecture;
using Microsoft.Extensions.Time.Testing;

public sealed class TokenCache(TimeProvider clock)
{
    private DateTimeOffset expires = DateTimeOffset.MinValue;

    public DateTimeOffset GetExpiry()
    {
        if (clock.GetUtcNow() >= expires)
        {
            expires = clock.GetUtcNow().AddMinutes(5);
        }

        return expires;
    }
}

public class TokenCacheTests
{
    private static Strategy<(FakeTimeProvider Clock, IReadOnlyList<TimeSpan> Advances)> Clocks()
    {
        return Strategy.ClocksWithAdvances(5, TimeSpan.FromMinutes(10), start => new FakeTimeProvider(start));
    }

    [PropertyTest]
    public void Token_IsNeverExpired([FromMethod(nameof(Clocks))] (FakeTimeProvider Clock, IReadOnlyList<TimeSpan> Advances) example)
    {
        TokenCache cache = new(example.Clock);

        foreach (var advance in example.Advances)
        {
            example.Clock.Advance(advance);
            Assert.True(cache.GetExpiry() > example.Clock.GetUtcNow());
        }
    }
}
```

| Method | Generates |
|---|---|
| `Strategy.Clocks(create)` | One clock |
| `Strategy.ClocksWithAdvances(count, maxJump, create)` | A clock, and steps to move it by |
| `Strategy.SkewedClocks(count, maxSkew, create)` | Clocks that disagree by at most `maxSkew`, for tests of distributed systems |

A `TimeProvider` parameter gets no value by itself, and the build warns about it (CON109).

## See also

- [Reference: Time strategies](../reference/time-strategies.md)
- [How to test DST-sensitive code](test-dst-sensitive-code.md)
