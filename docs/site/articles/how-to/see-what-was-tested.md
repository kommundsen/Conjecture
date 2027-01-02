# How to see what a property tested

A property can pass because your code is right, or because the examples never reached the interesting part. The test output tells you which.

## Read the summary

The output of a passing test says what kinds of values each parameter got:

```csharp
[PropertyTest]
public void Search_finds_every_item(List<int> items, int x)
{
    Assert.Equal(items.Contains(x), Search(items, x));
}
```

```text
Tested 100 examples.
  items: empty 10%, 1 item 11%, 2 to 5 items 24%, more 55%
  x: below -1000 36%, -834 to -1 10%, 0 1%, 1 to 513 7%, above 1000 46%
```

- A range such as `1 to 513` has the smallest and the largest number that came up between 0 and 1000, or between -1000 and 0.
- Numbers that are all of one kind show as a range, such as `age: 18 to 99` or `password: 8 to 20 characters`.
- Dates, times and durations show the first and the last, such as `day: 2026-01-01 to 2026-12-31`.
- Records, tuples and other objects show what is in them:

  ```text
    order.Id: 12 to 998 36%, above 1000 64%
    order.Day: 2026-01-01 to 2026-12-31
    order.Quantity: 1 to 99
  ```

  At most 5 lines for each parameter, and 20 in all. `and 3 more values` says how many are left out.
- Some types, such as `Guid`, and calculated properties are left out.
- Examples that `Property.Assume` rejected are only counted.

Test Explorer and Rider show the output with the test. On the command line, `dotnet test` hides the output of passing tests. To see it:

- With Microsoft.Testing.Platform, use `dotnet test --output Detailed`.
- With VSTest, use `dotnet test --logger "console;verbosity=detailed"`.

You use Microsoft.Testing.Platform if `global.json` has `"test": { "runner": "Microsoft.Testing.Platform" }`.

`Property.ForAll` and `Property.ForAllEqual` in a `[Fact]`, `[Test]` or `[TestMethod]` write the summary to the output of that test too, unless you [set another logger](configure-logging.md#supply-a-custom-logger). To leave it out, pass `new ConjectureSettings { Logger = NullLogger.Instance }`, from `Microsoft.Extensions.Logging.Abstractions`. Inside another property they write nothing, because they run once for each example. `Property.ForAllSizes` writes the sizes that it tried, and the seed.

The summary also says what happened to the [bugs that the test skips](find-several-bugs.md#see-when-a-known-bug-is-fixed).

## Count a kind of example

The summary above doesn't say how often `x` was in the list. Give those examples a label:

```csharp
Property.Label("x is in the list", items.Contains(x));
```

```text
  x is in the list: 10%
```

A label that fewer than 1% of the examples have shows a count, such as `3 of 1000 examples`. One that no example has shows `never`.

Call `Property.Label` in every example, before anything that returns early or changes the values. An example that doesn't get there counts as one without the label.

Examples that a [known bug](find-several-bugs.md#skip-a-bug-that-you-know) skips count too, if they got to the label before they failed. So a label can show a share of more examples than the summary says it tested.

To count several kinds, leave out the condition and put the kind in the text:

```csharp
Property.Label($"{(items.Count > 100 ? "long" : "short")} list");
```

```text
  short list: 97%
  long list: 3%
```

The summary shows at most 20 labels, so don't use one for each value.

## Require a share

With `atLeast`, the test fails when too few examples have the label:

```csharp
Property.Label("x is in the list", items.Contains(x), atLeast: 0.3);
```

```text
Only 12.75% of 400 examples had the label "x is in the list", but the test asks for at least 30%. Change the strategy so that it comes up more often.
```

Then make a strategy that gives more of them, for example one that picks `x` from the list half of the time:

```csharp
Strategy<(List<int> Items, int X)> searches =
    from items in Strategy.Lists(Strategy.Integers<int>())
    from x in items.Count > 0
        ? Strategy.OneOf(Strategy.ElementOf(items), Strategy.Integers<int>())
        : Strategy.Integers<int>()
    select (items, x);
```

With `atMost`, the test fails when too many examples have the label. Use it for something that may happen now and then, but not often:

```csharp
Property.Label("the list is empty", items.Count == 0, atMost: 0.02);
```

```text
9.41% of 404 examples had the label "the list is empty", but the test asks for at most 2%. If the code is right, change the strategy or the limit.
The simplest example with the label:
items = []
Reproduce with: [PropertyTest(Seed = 0x2A)]
```

The message shows the simplest example with the label that the run saw. It isn't shrunk further.

`atMost: 0` allows none, so one example fails the test. You can give both limits.

### Why the test sometimes runs more examples

By chance, only 7 of 100 examples can have a label that 10% normally have. The other way round, 5 can have a label that 1% have. So when the share is outside your limits, Conjecture runs more examples, to be sure that it isn't chance. It stops after 12,800 examples or about 10 seconds.

- When the share is close to the limit, a test can run thousands of examples. Leave room: ask for `atLeast` 10% when it is usually 20%, and for `atMost` 2% when it is usually under 1%.
- When it still isn't clear in the end, the test passes and the output has a warning. For `atMost`, the warning shows the simplest example with the label too.

## Limits

- Outside of a property test, and for an `[Example]`, `Property.Label` does nothing.
- It also does nothing in the commands of `Property.ForAllParallel`.
