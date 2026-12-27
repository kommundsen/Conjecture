# How to test DateOnly and TimeOnly boundary conditions

The end of a month, 29 February, midnight and noon cause many bugs in date arithmetic. Default `DateOnly` and `TimeOnly` parameters already have some of these values. The extensions on this page give nothing else, for code where they matter.

## Dates

| Method | Generates |
|---|---|
| `.NearMonthBoundary()` | The first or last day of a month, from 2000 to 2099 |
| `.NearLeapDay()` | 28 or 29 February or 1 March of a leap year, from 1970 to 2400 |

Chain them after `Strategy.DateOnlyValues()`. With limits, such as `Strategy.DateOnlyValues(from, to)`, the dates stay within them instead of the years in the table:

```csharp
using Conjecture;

public class SubscriptionTests
{
    private static Strategy<DateOnly> MonthBoundaries()
    {
        return Strategy.DateOnlyValues().NearMonthBoundary();
    }

    [PropertyTest]
    public void Renewal_AfterTwoMonths_IsTheSameInOneOrTwoSteps([FromMethod(nameof(MonthBoundaries))] DateOnly start)
    {
        Assert.Equal(start.AddMonths(2), start.AddMonths(1).AddMonths(1));
    }
}
```

This test fails for a start such as 31 January: one month later is 28 February, and another month later 28 March. Count the months from the first day instead.

## Times

| Method | Generates |
|---|---|
| `.NearMidnight()` | Times within 30 seconds of midnight, on both ends of the day |
| `.NearNoon()` | Times within 30 seconds of 12:00 |
| `.NearEndOfDay()` | Times in the last 30 seconds of the day |

Chain them after `Strategy.TimeOnlyValues()`:

```csharp
public class NightShiftTests
{
    private static readonly TimeOnly Start = new(22, 0);
    private static readonly TimeOnly End = new(6, 0);

    private static Strategy<TimeOnly> AroundMidnight()
    {
        return Strategy.TimeOnlyValues().NearMidnight();
    }

    [PropertyTest]
    public void NightShift_CoversMidnight([FromMethod(nameof(AroundMidnight))] TimeOnly time)
    {
        Assert.True(time.IsBetween(Start, End));
    }
}
```

This one passes, because `IsBetween` handles a range that crosses midnight. `time >= Start && time <= End` doesn't, and fails.

## See also

- [Reference: Time strategies](../reference/time-strategies.md)
- [Explanation: Why time bugs are disproportionately dangerous](../explanation/time-bugs.md)
