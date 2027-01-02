# How to find several bugs in one run

A failing test shows each different failure it found, not only the first one. When you can't fix a bug yet, tell the test about it, and the next run looks past it.

## Read a message with several failures

Take a property that writes a text and reads it back:

```csharp
[PropertyTest]
public void Text_survives_a_round_trip(string text)
{
    Assert.Equal(text, Read(Write(text)));
}
```

If `Write` loses line breaks and `Read` can't handle two spaces, one run can show both:

```text
Found 2 different failures.

Failure 1 of 2:
Falsifying example found after 10 examples (shrunk 3 times)
text = "\r"
Reproduce with: [PropertyTest(Seed = 0x3)]
Xunit.Sdk.EqualException: Assert.Equal() Failure: Strings differ
...

Failure 2 of 2:
Falsifying example found after 71 examples (shrunk 1 time)
text = "  "
Reproduce with: [PropertyTest(Seed = 0x3)]
System.FormatException: Two spaces.
   at MyApp.Notes.Read(String text) in Notes.cs:line 12

The stack trace below is from failure 1.
```

xUnit shows the stack trace of the first failure after the message, so the last line says which one it is. With `Property.ForAll`, that is the whole exception.

Two failures are different when they have another type of exception, or come from another place in your code. So two assertions in one test count as two failures. This isn't always right:

- One assertion counts as one failure, even when two bugs break it. Skip the first bug, as described below, to see the second one.
- The same call twice in one statement counts as one failure, such as the casts in `(decimal)price + (decimal)amount`, because the stack traces look the same. Without debug symbols (a `.pdb` file), they count as two.
- One example shows one failure. With `Property.ForAllFaults`, that is the first call that fails the test.
- One bug can give several failures, when it ends in another exception for another input. Fix the first one and run the test again.

After the first failure, the test runs the rest of its examples, for at most 5 seconds or until it has 5 different failures.

Conjecture [saves an example](manage-example-database.md) of each failure. After you fix one bug, the next run tries the other ones first.

## Skip a bug that you know

A bug that you can't fix yet, for example in a library, hides the ones behind it. Say which inputs have it, before the code that fails:

```csharp
[PropertyTest]
public void Text_survives_a_round_trip_except_for_line_breaks(string text)
{
    Property.KnownBug("#123: loses line breaks", text.Contains('\r'));
    Assert.Equal(text, Read(Write(text)));
}
```

When an example with a `\r` fails, Conjecture tries another one instead. All other failures still fail the test.

If you know the bug by its exception, pass a function that recognizes it:

```csharp
Property.KnownBug("#124: two spaces", exception => exception is FormatException);
```

The function can look at the input as well, which is the most exact way:

```csharp
Property.KnownBug("#124: two spaces", exception => exception is FormatException && text.Contains("  "));
```

Be as exact as you can. With only a condition, every failure of those inputs is skipped, also one from a new bug.

This works in `[PropertyTest]`, in `Property.ForAll`, in both implementations of `Property.ForAllEqual`, [with `Property.ForAllFaults`](test-clean-up-after-failures.md#skip-a-bug-that-you-know) and in the commands of a state machine.

## Limit how much a known bug hides

A condition can come to match more inputs than you expect, for example after a change of the strategy. Less is then tested, and the test still passes. A [label with `atMost`](see-what-was-tested.md#require-a-share) fails the test instead:

```csharp
[PropertyTest]
public void Text_survives_a_round_trip_with_few_line_breaks_skipped(string text)
{
    var losesLineBreaks = text.Contains('\r');
    Property.Label("has #123", losesLineBreaks, atMost: 0.2);
    Property.KnownBug("#123: loses line breaks", losesLineBreaks);
    Assert.Equal(text, Read(Write(text)));
}
```

Put the label before the code that fails. An example that fails doesn't get to a label after that code, so the cap would never count it.

## See when a known bug is fixed

`Property.KnownBug` still runs the example, unlike `Property.Assume`. So the [test output](see-what-was-tested.md) of a passing test can tell what happened to each bug:

```text
Tested 100 examples.
  text: empty 5%, 1 character 6%, 2 to 10 characters 24%, more 65%
  known bug "#123: loses line breaks": skipped 14 failing examples
  known bug "#124: two spaces": may be fixed, because 100 examples passed that could fail with it
```

- `skipped` means that the bug is still there.
- `may be fixed` means that no example failed with it. For a rare bug, that can be chance. Remove the line and run the test with more examples to be sure.
- `no example could fail with it` means that the condition was never true.

`dotnet test` hides the output of passing tests, so look at it now and then: [How to see what a property tested](see-what-was-tested.md#read-the-summary) says how.

When nearly every example fails with a known bug, too little is tested, and the test fails with a `ConjectureException` that names the bug. Change the strategy so that it avoids those inputs.

## Report only the first failure

A test then stops at the first failing example:

```csharp
[PropertyTest(ReportMultipleBugs = false)]
public void Only_the_first_failure(string text)
{
    Assert.Equal(text, Read(Write(text)));
}
```

For all tests:

```csharp
[assembly: ConjectureSettings(ReportMultipleBugs = false)]
```

## Limits

- A test that [runs for a set time](test-longer-in-ci.md) stops after the run that finds the first failure. That run still looks for other ones.
- `Property.ForAllParallel`, `Property.ForAllSizes` and `Property.FindCounterexample` stop at the first failure.
- Outside of a property test, for an `[Example]` and in the commands of `Property.ForAllParallel`, `Property.KnownBug` does nothing.
- A test that never returns can't be skipped, because it doesn't fail.

## See also

- [How to reproduce a failure](reproduce-a-failure.md)
- [How to see what a property tested](see-what-was-tested.md)
- [Reference: Settings](../reference/settings.md)
