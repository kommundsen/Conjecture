# How to configure logging

Conjecture emits structured log events covering assumption rejection rates, shrink progress, timing, and failures. With all three test frameworks, the log is in the output of the test.

## Auto-wired output

Each adapter routes Conjecture logs to the test framework's native output automatically:

# [xUnit v3](#tab/xunit-v3)

Logs appear in the xUnit v3 test output automatically. No configuration required.

```csharp
using Conjecture;
using Xunit;

public class MyTests
{
    [PropertyTest]
    public void Reverse_TwiceIsIdentity(List<int> xs)
    {
        Assert.Equal(xs, xs.AsEnumerable().Reverse().Reverse().ToList());
    }
}
```

# [NUnit](#tab/nunit)

Logs appear in `TestContext.Out` automatically. No configuration required.

```csharp
using Conjecture;
using NUnit.Framework;

[TestFixture]
public class MyTests
{
    [PropertyTest]
    public void Reverse_TwiceIsIdentity(List<int> xs)
    {
        Assert.That(xs.AsEnumerable().Reverse().Reverse(), Is.EqualTo(xs));
    }
}
```

# [MSTest](#tab/mstest)

Logs appear in the output of the test automatically. No configuration required.

```csharp
using Conjecture;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class MyTests
{
    [PropertyTest]
    public void Reverse_TwiceIsIdentity(List<int> xs)
    {
        CollectionAssert.AreEqual(xs, xs.AsEnumerable().Reverse().Reverse().ToList());
    }
}
```

***

`Property.ForAll` and the other methods of `Property` do the same in a `[Fact]`, `[Test]` or `[TestMethod]`, unless you pass a logger.

## Typical output

A passing run:

```text
[Information] Tested 100 examples.
  xs: empty 10%, 1 item 11%, 2 to 5 items 24%, more 55%
```

See [How to see what a property tested](see-what-was-tested.md) for what it says.

A failing run:

```text
[Error] Property test failed after 23 example(s), seed=0x00000000DEADBEEF
```

A targeted run adds targeting events:

```text
[Information] Tested 50 examples.
  xs: empty 8%, 1 item 14%, 2 to 5 items 20%, more 58%
[Information] Targeting started: labels=list_length
[Information] Targeting complete: labels=list_length, best=list_length:87
```

## Supply a custom logger

Pass an `ILogger` via `ConjectureSettings.Logger` to integrate Conjecture events into your application's logging pipeline:

```csharp
using Microsoft.Extensions.Logging;

ILoggerFactory factory = LoggerFactory.Create(builder =>
    builder.AddConsole().SetMinimumLevel(LogLevel.Debug));

ILogger logger = factory.CreateLogger("Conjecture");

ConjectureSettings settings = new() { Logger = logger, MaxExamples = 200 };
```

To suppress all output:

```csharp
using Microsoft.Extensions.Logging.Abstractions;

ConjectureSettings settings = new() { Logger = NullLogger.Instance };
```

## Log event catalog

The texts can change in any version. The IDs don't get another meaning.

| EventId | Level | Message template |
|---|---|---|
| 1 | Debug | `Generation complete: valid={Valid}, unsatisfied={Unsatisfied}, elapsed={DurationMs}ms` |
| 2 | Debug | `Shrinking started: {NodeCount} nodes` |
| 3 | Debug | `Shrinking complete: {NodeCount} nodes, {ShrinkCount} steps, elapsed={DurationMs}ms` |
| 4 | Information | `Targeting started: labels={Labels}` |
| 5 | Information | `Targeting complete: labels={Labels}, best={BestScores}` |
| 6 | Information | `Replaying the saved example: testId={TestId}` |
| 7 | Warning | `High assumption rejection: {Unsatisfied} unsatisfied vs {Valid} valid (limit={Limit})` |
| 8 | Warning | `Database error: {ErrorMessage}` |
| 9 | Error | `Property test failed after {ExampleCount} example(s), seed={Seed}` |
| 10 | Debug | `Shrink pass {PassName}: progress={MadeProgress}` |
| 11 | Debug | `Database saved: testId={TestId}` |
| 12 | Debug | `Targeting step: label={Label} improved to score={NewScore}` |
| 13 | Information | `{Tested}`, the summary of what was tested |
| 14 | Warning | `{Uncertainty}`, for a label that may be too rare |

The test output leaves out the Debug events. To see them, pass your own logger to `Property.ForAll` and set its level to `LogLevel.Debug`.
