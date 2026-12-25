# How to test time-dependent code

Generate time values near the moments where bugs hide, and clocks that your test controls.

## Generate boundary dates

Chain extension methods on `Strategy.DateTimeOffsets()` to target problematic time regions:

```csharp
using Conjecture;

[PropertyTest]
public bool MidnightRollover_HandledCorrectly(int x)
{
    DateTimeOffset dt = Strategy.DateTimeOffsets().NearMidnight().Sample();
    return FormatDate(dt).Contains(dt.Year.ToString());
}
```

Available boundary extensions:

| Method | Targets |
|---|---|
| `.NearMidnight()` | +/-30 min of midnight UTC |
| `.NearLeapDay()` | +/-1 day of Feb 29 |
| `.NearEpoch()` | Unix epoch, Y2K38, min/max date |
| `.NearDstTransition(zone?)` | +/-1 hour of a DST transition |

## Create clocks

The clock strategies work with any clock type. You pass a function that creates a clock from its start. The examples use `FakeTimeProvider` from Microsoft:

```bash
dotnet add package Microsoft.Extensions.TimeProvider.Testing
```

Generate clocks that disagree by at most five seconds, for tests of distributed systems:

```csharp
using Microsoft.Extensions.Time.Testing;

[PropertyTest]
public bool LeaderElection_ConvergesUnderSkew(int x)
{
    var clocks = Strategy.SkewedClocks(3, TimeSpan.FromSeconds(5), start => new FakeTimeProvider(start)).Sample();

    Cluster cluster = new(clocks);
    cluster.RunElection();
    return cluster.HasSingleLeader;
}
```

## Use a clock as a property parameter

A `TimeProvider` parameter gets no value by itself, and the build warns about it (CON109). Write a provider and name it with `[From<T>]`:

```csharp
public sealed class ClockProvider : IStrategyProvider<FakeTimeProvider>
{
    public Strategy<FakeTimeProvider> Create()
    {
        return Strategy.Clocks(start => new FakeTimeProvider(start));
    }
}

[PropertyTest]
public bool Scheduler_FiresOnTime([From<ClockProvider>] FakeTimeProvider clock)
{
    Scheduler scheduler = new(clock);
    scheduler.ScheduleAt(clock.GetUtcNow() + TimeSpan.FromMinutes(5));
    clock.Advance(TimeSpan.FromMinutes(5));
    return scheduler.HasFired;
}
```

## See also

- [Reference: Time strategies](../reference/time-strategies.md) — full API surface
- [Reference: Strategies](../reference/strategies.md) — core `Strategy.DateTimeOffsets()`, `Strategy.TimeSpans()`, etc.
