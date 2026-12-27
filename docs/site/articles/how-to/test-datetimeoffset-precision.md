# How to test DB provider DateTimeOffset precision

A `DateTimeOffset` counts in steps of 100 nanoseconds and has an offset from UTC. Many database columns keep less: `timestamptz` in PostgreSQL has microseconds and no offset, and `datetimeoffset(3)` in SQL Server has milliseconds. The value that you read back is then not the one that you wrote.

The examples use a small repository that stores milliseconds since 1970, which loses both. Replace it with your own:

```csharp
public sealed class EventRepository
{
    private readonly Dictionary<Guid, long> rows = [];

    public Guid Save(DateTimeOffset time)
    {
        var id = Guid.NewGuid();
        rows[id] = time.ToUnixTimeMilliseconds();
        return id;
    }

    public DateTimeOffset Load(Guid id)
    {
        return DateTimeOffset.FromUnixTimeMilliseconds(rows[id]);
    }
}
```

## Test the precision

`.WithPrecision(...)` cuts each value to the precision that your column has. The value should then survive:

```csharp
using Conjecture;

public class EventPrecisionTests
{
    private static Strategy<DateTimeOffset> Milliseconds()
    {
        return Strategy.DateTimeOffsets().WithPrecision(TimeSpan.FromMilliseconds(1));
    }

    [PropertyTest]
    public void Event_KeepsItsTime([FromMethod(nameof(Milliseconds))] DateTimeOffset time)
    {
        EventRepository repository = new();

        Assert.Equal(time, repository.Load(repository.Save(time)));
    }
}
```

Without `WithPrecision`, the test fails, and the message shows what gets lost. Decide then if your code should cut the value before it saves it, or if the column needs more precision.

## Test the offset

`==` compares moments and ignores the offset, so the test above passes although the repository always returns UTC. If the offset matters to your code, compare it too. `.WithStrippedOffset()` gives each value with a random offset, together with the same clock time at offset zero, which is what a library returns that drops the offset without converting to UTC:

```csharp
public class EventOffsetTests
{
    private static Strategy<(DateTimeOffset Original, DateTimeOffset Stripped)> Times()
    {
        return Strategy.DateTimeOffsets().WithPrecision(TimeSpan.FromMilliseconds(1)).WithStrippedOffset();
    }

    [PropertyTest]
    public void Event_IsConvertedToUtc([FromMethod(nameof(Times))] (DateTimeOffset Original, DateTimeOffset Stripped) time)
    {
        EventRepository repository = new();

        var loaded = repository.Load(repository.Save(time.Original));

        Assert.Equal(time.Original, loaded);
        Assert.True(time.Original.Offset == TimeSpan.Zero || loaded != time.Stripped);
    }
}
```

## See also

- [Reference: Time strategies](../reference/time-strategies.md)
- [How to test DST-sensitive code](test-dst-sensitive-code.md)
- [Explanation: Why time bugs are disproportionately dangerous](../explanation/time-bugs.md)
