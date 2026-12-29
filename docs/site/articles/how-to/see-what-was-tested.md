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
  x: below -1000 36%, -1000 to -1 10%, 0 1%, 1 to 1000 7%, above 1000 46%
```

- Numbers that are all of one kind show as a range, such as `age: 18 to 99` or `password: 8 to 20 characters`.
- Dates, times and durations show the first and the last, such as `day: 2026-01-01 to 2026-12-31`.
- Records, tuples and other objects show what is in them:

  ```text
    order.Id: 1 to 1000 36%, above 1000 64%
    order.Day: 2026-01-01 to 2026-12-31
    order.Quantity: 1 to 1000
  ```

  That goes three levels deep, such as `order.Buyer.Address.City`, with at most 5 lines for each parameter and 20 for all of them. The parts closest to the parameter come first, and `and 3 more values` says how many are left out. Calculated properties are left out, because reading them would run your code.
- Other types that Conjecture can't sort into kinds, such as `Guid`, are left out.
- When a list or string may get more than 100,000 items or characters above its minimum, the summary says where the sizes stopped, because larger ones are never made.
- Examples that `Property.Assume` rejected are only counted. Those of the targeting phase are left out.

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

### Why the test sometimes runs more examples

Of 100 random examples, 7 can have a label that 10% of all examples have. Failing right away would make the test fail now and then without a reason. So when the share is too low, Conjecture runs more examples until that can't be chance. It stops after 12,800 examples, or after 10 seconds, or after as long as the first examples took if that is longer.

- A label that comes up often enough costs nothing extra.
- A label that never comes up fails a test with `atLeast: 0.1` after 200 examples.
- When the share is close to the limit, a test can run thousands of examples. Ask for clearly less than you expect, such as 10% when it is usually 20%.
- When it still isn't clear in the end, the test passes and the output has a warning.

## Limits

- Outside of a property test, and for an `[Example]`, `Property.Label` does nothing.
- It also does nothing in the commands of `Property.ForAllParallel`.
