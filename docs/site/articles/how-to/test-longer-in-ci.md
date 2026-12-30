# How to test longer in CI

A property tries 100 examples by default, which takes milliseconds for most code. A build at night has more time, and can find bugs that need rare values.

## Set the time for all properties

Set `CONJECTURE_DURATION_SECONDS`. Each property then repeats its usual run with new seeds, until the time is up or an example fails. This GitHub Actions workflow tests every property for one minute each night:

```yaml
on:
  schedule:
    - cron: '0 2 * * *'

jobs:
  long-tests:
    runs-on: ubuntu-latest
    timeout-minutes: 120
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
      - run: dotnet test
        env:
          CONJECTURE_DURATION_SECONDS: 60
      - uses: actions/upload-artifact@v4
        if: failure()
        with:
          name: failing-examples
          path: '**/*.conjecture.txt'
```

Every property takes the full time, so count them first: 90 properties of one minute take 90 minutes if they run one after another. xUnit runs test classes at the same time, NUnit and MSTest only when you turn that on. A [`TimeLimit`](../reference/settings.md#limit-the-time-of-a-test) in the code doesn't count in these runs. Finding the smallest failing example can take another minute, so leave some room in the limits of the build and of the test framework, such as `Timeout`.

Some tests don't run longer:

- `Property.ForAllSizes` decides itself how long it measures.
- `Property.ForAllFaults` in a `[Fact]`, `[Test]` or `[TestMethod]` has no random values, so each run would be the same.
- A `Property.ForAll` inside another property. The outer one runs longer.
- Tests that don't use Conjecture.

## Repeat a failure

You don't need the long run again. The message has the values and a seed as usual, and with that seed the normal, short run finds the failure. The number of examples in the message is for the whole time, so the short run needs fewer:

```csharp
[PropertyTest(Seed = 0x1F2E3D4C5B6A7988)]
public bool Total_is_never_negative(List<int> amounts) => ...;
```

You can also download the [saved example](manage-example-database.md) from the build and put it next to the test's source file. Conjecture then tries it first. To keep the values for good, write them as an [`[Example]`](../reference/attributes.md#example).

## Set the time for one property

For a property that should always run longer, set `DurationSeconds`:

```csharp
[PropertyTest(DurationSeconds = 10)]
public bool Parser_never_crashes(string text) => ...;
```

`Property.ForAll` takes the time in its settings:

```csharp
await Property.ForAll(
    Strategy.Strings(),
    text => Parser.TryParse(text, out _),
    new ConjectureSettings { Duration = TimeSpan.FromSeconds(10) });
```

## See also

- [How to see what was tested](see-what-was-tested.md), which shows how many examples fit in the time
- [Settings reference](../reference/settings.md#run-longer-without-changing-the-code)
