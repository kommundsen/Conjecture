# How to configure logging

Conjecture writes a log to the output of the test. This works by itself with xUnit v3, NUnit and MSTest, also for `Property.ForAll` in a `[Fact]`, `[Test]` or `[TestMethod]`.

A test that passes shows [what it tested](see-what-was-tested.md):

```text
[Information] Tested 100 examples.
  xs: empty 10%, 1 item 11%, 2 to 5 items 24%, more 55%
```

A test that fails shows the seed:

```text
[Error] Property test failed after 23 example(s), seed=0x00000000DEADBEEF
```

With [targeted testing](use-targeted-testing.md), it also shows the best number:

```text
[Information] Tested 50 examples.
  xs: empty 8%, 1 item 14%, 2 to 5 items 20%, more 58%
[Information] Targeting started: labels=list_length
[Information] Targeting complete: labels=list_length, best=list_length:87
```

## Supply a custom logger

Pass an `ILogger` in the settings of `Property.ForAll`:

```csharp
using Microsoft.Extensions.Logging;

ILoggerFactory factory = LoggerFactory.Create(builder =>
    builder.AddConsole().SetMinimumLevel(LogLevel.Debug));

ILogger logger = factory.CreateLogger("Conjecture");

ConjectureSettings settings = new() { Logger = logger, MaxExamples = 200 };
```

To turn the log off:

```csharp
using Microsoft.Extensions.Logging.Abstractions;

ConjectureSettings settings = new() { Logger = NullLogger.Instance };
```

The test output leaves out the Debug events. To see them, pass a logger with the level `LogLevel.Debug`.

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
