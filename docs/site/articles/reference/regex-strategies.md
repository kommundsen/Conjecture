# Regex strategies reference

Strategies for strings that match, or don't match, a regular expression. They are in `Conjecture.Core`.

## `Strategy.Matching`

```csharp
Strategy<string> Strategy.Matching(string pattern, RegexStrategyOptions? options = null)
Strategy<string> Strategy.Matching(Regex regex,   RegexStrategyOptions? options = null)
```

Generates strings that match the pattern.

| Parameter | Description |
|---|---|
| `pattern` | A .NET regex pattern |
| `regex` | A `Regex`. Its [`RegexOptions`](#regexoptions-support) count too |
| `options` | Which characters to use, see [`RegexStrategyOptions`](#regexstrategyoptions) |

A failing string shrinks to a shorter and simpler one that still matches.

## `Strategy.NotMatching`

```csharp
Strategy<string> Strategy.NotMatching(string pattern, RegexStrategyOptions? options = null)
Strategy<string> Strategy.NotMatching(Regex regex,   RegexStrategyOptions? options = null)
```

Generates strings that don't match the pattern. Many of them almost match, because Conjecture starts with a string that matches and adds, removes or replaces one character. If the string still matches after many tries, it uses a random one.

## Known formats

| Strategy | Pattern | Generates |
|---|---|---|
| `Strategy.UrlStrings()` | `KnownRegex.Url` | HTTP and HTTPS addresses |
| `Strategy.GuidStrings()` | `KnownRegex.Guid` | GUIDs with hyphens |
| `Strategy.IPv4Strings()` | `KnownRegex.IPv4` | IPv4 addresses |
| `Strategy.IPv6Strings()` | `KnownRegex.IPv6` | IPv6 addresses, in full or compressed form |
| `Strategy.DateStrings()` | `KnownRegex.Date` | Dates (`YYYY-MM-DD`). The day can be too high for the month |
| `Strategy.TimeStrings()` | `KnownRegex.Time` | Times (`HH:MM:SS`) |
| `Strategy.CreditCardStrings()` | `KnownRegex.CreditCard` | Card numbers with 16 digits. The check digit can be wrong |

For email addresses, use [`Strategy.EmailAddressStrings()`](string-strategies.md) or `Strategy.Matching(KnownRegex.Email)`.

For text that is *not* in a format, pass its pattern to `NotMatching`:

```csharp
Strategy<string> notEmail = Strategy.NotMatching(KnownRegex.Email);
```

You can also use the patterns themselves:

```csharp
using System.Text.RegularExpressions;
using Conjecture;

Regex emailPattern = KnownRegex.Email;
Regex urlPattern   = KnownRegex.Url;
Regex uuidPattern  = KnownRegex.Guid;
Regex isoDatePattern = KnownRegex.Date;
Regex creditCardPattern = KnownRegex.CreditCard;
```

## `RegexStrategyOptions`

```csharp
public sealed class RegexStrategyOptions
{
    public UnicodeCoverage UnicodeCoverage { get; init; } = UnicodeCoverage.Ascii;
}
```

| Property | Type | Default | Description |
|---|---|---|---|
| `UnicodeCoverage` | `UnicodeCoverage` | `Ascii` | Which characters stand for escapes such as `\d` and `\p{L}`, and for parts such as `.` and `[^a]`, which don't name the characters that they match. |

### `UnicodeCoverage`

| Value | Behaviour |
|---|---|
| `Ascii` (default) | Printable ASCII, so `\p{L}` gives ASCII letters and `\d` gives `0`–`9`. `\s` also gives tabs and line breaks. When nothing in ASCII matches, such as for `\p{IsGreek}`, other characters are used. |
| `Full` | All matching characters up to U+FFFF. So there are no emoji such as `😀`, because .NET patterns see those as two characters. Half of the strings are still ASCII, so that a failure isn't only found with rare characters. Use it to find out if your code handles every string that the pattern matches: in .NET, `\d` also matches `٣`. |

```csharp
// Default: ASCII only
Strategy<string> s1 = Strategy.Matching(@"\p{L}+");

// All characters up to U+FFFF
Strategy<string> s2 = Strategy.Matching(
    @"\p{L}+",
    new RegexStrategyOptions { UnicodeCoverage = UnicodeCoverage.Full });
```

Neither gives half of a surrogate pair, unless the pattern asks for it. On a parameter, write `[StrategyRegex(@"\p{L}+", UnicodeCoverage = UnicodeCoverage.Full)]`.

## `RegexOptions` support

When you pass a `Regex`, these options change what is generated:

| Option | Effect |
|---|---|
| `IgnoreCase` | Letters are upper or lower case, equally often |
| `Singleline` | `.` can also be a line break (`\n`) |
| `Multiline` | `^` and `$` also match at the start and end of a line |

## Supported regex syntax

All of the usual .NET syntax works, including:

- Literal characters, character classes (`[a-z]`, `[^0-9]`)
- Shorthand escapes (`\d`, `\w`, `\s`, `\D`, `\W`, `\S`)
- Unicode categories (`\p{L}`, `\P{Lu}`)
- Character escapes (`\u00E6`, `\x41`, `\033`, `\cA`)
- Quantifiers (`*`, `+`, `?`, `{m,n}`)
- Alternation (`a|b|c`)
- Groups: capturing, non-capturing and named (`(?<name>…)`)
- Lookahead and lookbehind: `(?=…)`, `(?!…)`, `(?<=…)`, `(?<!…)`
- Backreferences (`\1`, `\k<name>`)
- Conditionals (`(?(cond)yes|no)`)

Possessive quantifiers (`*+`, `++`, `?+`) don't work, because .NET doesn't have them.

## `Strategy.ReDoSStrings`

```csharp
Strategy<string> Strategy.ReDoSStrings(string pattern, int maxMatchMilliseconds = 5)
Strategy<string> Strategy.ReDoSStrings(Regex regex,   int maxMatchMilliseconds = 5)
```

Generates strings that make a regex slow. Use it to find out if a pattern has [catastrophic backtracking](../explanation/regex-catastrophic-backtracking.md).

| Parameter | Description |
|---|---|
| `pattern` or `regex` | The regex to test |
| `maxMatchMilliseconds` | How long Conjecture lets a match run while it looks for slow strings. 5 by default |

### How it works

Conjecture looks for a repeat or a choice (`|`) inside a repeat, such as `(a+)+` and `(a|aa)*`, and repeats those parts many times. It adds a `\0` at the end, so that the match fails and the regex has to try every other way to match.

It measures how long each match takes and moves toward slower strings with [targeted testing](../explanation/targeted-testing.md). Shrinking then removes characters while the text is still too slow.

### Labels

The strategy's `Label` says what it found:

| Label | Meaning |
|---|---|
| `"redos:hunter"` | The pattern has a repeat or a choice inside a repeat, and the strings aim at it. |
| `"redos:no-nested-quantifiers"` | The pattern has neither. The strategy is the same as `Strategy.Matching`. |
| `"redos:non-backtracking"` | The regex has `RegexOptions.NonBacktracking`, which never backtracks. The strategy is the same as `Strategy.Matching`. |

### Example

```csharp
using System.Text.RegularExpressions;
using Conjecture;

public class UserInputTests
{
    private static readonly Regex Input = new("^(a+)+$", RegexOptions.None, TimeSpan.FromMilliseconds(50));

    private static Strategy<string> HardInputs()
    {
        return Strategy.ReDoSStrings(Input, maxMatchMilliseconds: 50);
    }

    [PropertyTest]
    public void Input_IsMatchedInTime([FromMethod(nameof(HardInputs))] string text)
    {
        Input.IsMatch(text);
    }
}
```

The test fails with a `RegexMatchTimeoutException`. Always give the regex a timeout: without one, a match can take hours.

## See also

- [How to audit a regex for catastrophic backtracking](../how-to/audit-regex-for-redos.md)
- [How to test a regex validator](../how-to/test-regex-validator.md)
- [Explanation: How the regex strategies work](../explanation/regex-engine.md)
- [Explanation: Why nested quantifiers cause catastrophic backtracking](../explanation/regex-catastrophic-backtracking.md)
- [Reference: String strategies](string-strategies.md)
