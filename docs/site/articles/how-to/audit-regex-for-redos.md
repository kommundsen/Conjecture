# How to audit a regex for catastrophic backtracking

`Strategy.ReDoSStrings` makes texts that are hard for a regex, to find out if it suffers from [catastrophic backtracking](../explanation/regex-catastrophic-backtracking.md). A failure shrinks to a short text that is still slow.

## Write the property

Give the regex a timeout. The test then fails with a `RegexMatchTimeoutException` when a match takes too long:

```csharp
using System.Text.RegularExpressions;
using Conjecture;

public class NamePatternTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(50);
    private static readonly Regex Name = new(@"^(\w+\s?)+$", RegexOptions.None, Limit);

    private static Strategy<string> HardNames()
    {
        return Strategy.ReDoSStrings(Name, maxMatchMilliseconds: 50);
    }

    [PropertyTest]
    public void Name_IsMatchedInTime([FromMethod(nameof(HardNames))] string text)
    {
        Name.IsMatch(text);
    }
}
```

> [!WARNING]
> Don't measure a regex without a timeout. A match can take hours, and the test then doesn't end.

If the regex in your code has no timeout, make one with the same pattern and options for the test: `new Regex(regex.ToString(), regex.Options, limit)`.

## Choose the limits

The strategy tries each text with its own timeout, `maxMatchMilliseconds`, and measures the time to steer toward slower ones. Use the same value for both limits, or a lower one for the strategy.

On a busy machine a harmless regex can take a few milliseconds. Use 50 ms or more in CI. Texts that cause catastrophic backtracking take far longer than that.

## Read the failure

```text
Falsifying example found after 1 example (shrunk 97 times)
text = "aaaaaaaaaaaaaaaaaa\0"
System.Text.RegularExpressions.RegexMatchTimeoutException: The Regex engine has timed out ...
```

The strategy ends each text with `\0`, so that the pattern almost matches and the engine has to try every other way. The text is about as short as it can be for this limit, so it depends on the machine. Each further character makes it about twice as slow.

## Fix the regex

- Use `RegexOptions.NonBacktracking`, which never does this. It doesn't support lookarounds and backreferences.
- Or rewrite the pattern so that there is only one way to match a text, such as `^\w+(\s\w+)*\s?$`.
- Set a timeout in your code in any case, if the text comes from outside.

Run the test again after the fix. When the pattern has no repetition or choice inside a repetition, or the regex uses `NonBacktracking`, the strategy gives ordinary matching texts, and its `Label` says why: `redos:no-nested-quantifiers` or `redos:non-backtracking`.

## See also

- [How to test code for slowness](test-for-slowness.md)
- [Reference: `Strategy.ReDoSStrings`](../reference/regex-strategies.md#strategyredosstrings)
- [Explanation: Why nested quantifiers cause catastrophic backtracking](../explanation/regex-catastrophic-backtracking.md)
- [How to test a regex validator](test-regex-validator.md)
