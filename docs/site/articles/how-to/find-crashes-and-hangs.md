# How to find the input that crashes or hangs a test

Some bugs don't end with an exception. A method that never stops calling itself ends the whole process with a stack overflow, and a loop that never ends blocks the test run. Conjecture remembers the input of each running example, so you can still see which one did it.

## When the process crashes

This method should count the digits of a number, but forgets the negative ones:

```csharp
public static class Digits
{
    public static int Count(int number)
    {
        return number is >= 0 and < 10 ? 1 : 1 + Count(number / 10 == 0 ? number : number / 10);
    }
}

public class DigitsTests
{
    [PropertyTest]
    public void Count_IsAtLeastOne(int number)
    {
        Assert.True(Digits.Count(number) >= 1);
    }
}
```

The first run ends with `Stack overflow.` and a stack trace. Run the tests again. Conjecture tries the same input first, and shows it right before the crash:

```text
Conjecture: an earlier test process ended during an example of DigitsTests.Count_IsAtLeastOne. It runs again now. If the process ends again, this is the input:
number = -1357514531
Reproduce with: [PropertyTest(Seed = 0x2FFF47A783B15495)]
Stack overflow.
```

If several tests ran at the same time, there can be more than one such message. The last one has the input that ended the process.

Once the bug is fixed, the input is tried a last time and forgotten. To keep it, add it as an [`[Example]`](../reference/attributes.md).

### When xUnit runs with VSTest

VSTest hides all of this for xUnit v3. After a stack overflow, `dotnet test` waits for a minute and then shows only `Xunit.Sdk.TestPipelineException`. With a filter it also says `No test matches the given testcase filter`, and the other tests can even show as `Passed!`. NUnit and MSTest show the input as above.

Conjecture also writes the input to a file before it tries it again. Run the tests a second time, and look in the output folder of the test project:

```bash
cat bin/Debug/net10.0/.conjecture/running/crash.txt
```

The file is only there while the input still ends the process. To see the stack trace too, run the test project without `dotnet test`:

```bash
dotnet run --project MyProject.PropertyTests
```

With [Microsoft.Testing.Platform](add-to-existing-solution.md#your-solution-uses-xunit-v3), `dotnet test` shows the stack trace in the first run and the input in the second.

## When a test never ends

This method counts the names in a text such as `Dear {name}`. When a `}` is missing, `IndexOf` returns -1, and the search starts again at 0:

```csharp
public static class Template
{
    public static int CountNames(string text)
    {
        var count = 0;
        var start = 0;
        while ((start = text.IndexOf('{', start)) >= 0)
        {
            count++;
            start = text.IndexOf('}', start) + 1;
        }

        return count;
    }
}
```

Set a deadline for each example. The test then fails and shows the input, also when a loop never ends:

```csharp
[PropertyTest(DeadlineMilliseconds = 1000)]
public void CountNames_Ends(string text)
{
    Template.CountNames(text);
}
```

```text
An example took longer than the deadline of 1000 ms. It still ran after 6000 ms.
text = "{+{T"
Reproduce with: [PropertyTest(Seed = 0x3143CE81F752D929)]
```

A busy computer can hold up any test for seconds. So Conjecture waits longer for an example that misses its deadline: as long again, and at least 5 seconds. The first example of a test gets at least 30 seconds, because .NET also has to load and compile the code for it. If the example ends in that time, it is tried once more, and the test only fails when it is too slow again. If it is fast enough then, you get a warning. The first example gets none.

The message says so when a strategy was still making the input. If the strategy took more than a tenth of the time, the message shows how long it took and how long the test took, so you know where to look. When the test alone would have met the deadline, it also says that a strategy is slow.

Without a deadline, let the test hang for at least 30 seconds. Then stop the run, and start it again. Conjecture tries the input that was running, and fails the test when that takes longer than 30 seconds. If you stop the run earlier, the input isn't tried again, unless the process was killed.

.NET can't stop a loop. It goes on in the background until the test process ends, and keeps a processor busy. So fix this failure before others in the same run.

## In CI

A build server often starts with an empty folder, and then the second run can't know the input of the first. Run the tests a second time in the same job when they fail:

```bash
dotnet test || dotnet test
```

## Limits

- The input isn't shrunk, because each try would crash the process. Limit the values of the strategy to get a smaller one.
- The input is in the output folder, in `.conjecture/running/`. `crash.txt` there is for you, and the other files are for Conjecture. All of it is gone when you delete that folder, and a run in another configuration, such as `Release`, doesn't see it.
- After a change of the parameters or strategies, the input can become another one, or not fit at all.
- It needs `SaveExamples`, which is on by default.
- With a deadline, a synchronous test runs on a thread of its own. Code that uses `[ThreadStatic]` fields can notice. A test on an STA thread of Windows stays there, so a deadline can't stop its loops.
- Nothing is remembered while a debugger is attached, because stopping it kills the process. The deadline also can't stop a loop then.
- `Property.ForAllSizes` on its own remembers nothing. It finds [deep input](test-for-slowness.md#find-crashes-from-nested-input) and [calls that never end](test-for-slowness.md#find-calls-that-never-end) by itself, but a method that never stops calling itself still ends the process.

## See also

- [How to test damaged files](test-damaged-files.md)
- [How to reproduce a failure](reproduce-a-failure.md)
- [How to test code for slowness](test-for-slowness.md)
- [Reference: Settings](../reference/settings.md)
