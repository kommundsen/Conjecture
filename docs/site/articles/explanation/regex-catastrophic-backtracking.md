# Why nested quantifiers cause catastrophic backtracking

Some regular expressions take seconds, or even years, for a short text. If the text comes from a user, that user can stop your server. This is called ReDoS (regular expression denial of service).

## What happens

.NET's default regex engine tries one way through the pattern, and goes back to try another when it fails. Take the pattern `(a+)+$` and the text `"aaaa!"`. The inner `+` repeats the `a`, and the outer one repeats the group. So there are many ways to split up the four `a`s:

| Outer iterations | Inner lengths |
|---|---|
| 1 group | `[4]` |
| 2 groups | `[1,3]`, `[2,2]`, `[3,1]` |
| 3 groups | `[1,1,2]`, `[1,2,1]`, `[2,1,1]` |
| 4 groups | `[1,1,1,1]` |

The text ends with `!`, so none of them matches, but the engine has to try them all. For `n` characters, there are 2^(n-1) ways. With 30 that is over 500 million, and with 50 it's a million times more.

A choice can do the same. In `(a|aa)+$`, two `a`s are either one `aa` or two `a`s. The number of ways grows more slowly here, but it is still exponential.

## How Conjecture finds it

It's hard to find such a string by hand. `Strategy.ReDoSStrings`:

1. Looks for a repeat or a choice (`|`) inside a repeat.
2. Makes strings that repeat those parts many times.
3. Ends each string with `\0`, so that it almost matches.
4. Measures the time, and steers toward slower strings.

A failure shrinks to about the shortest string that is still too slow.

## How to fix it

| Fix | When to use |
|---|---|
| `RegexOptions.NonBacktracking` | For patterns without lookarounds, backreferences and atomic groups. This engine reads the text once and never backtracks. |
| Atomic groups, such as `(?>a+)` | For patterns that `NonBacktracking` doesn't support. The engine then doesn't go back into that part. |
| Rewrite the pattern | Remove the ambiguity. `(a+)+$` matches the same as `a+$`, which has only one repeat. |
| Timeout | Give the `Regex` a `MatchTimeout`. That limits the damage, but the pattern is still slow. |

## See also

- [How to audit a regex for catastrophic backtracking](../how-to/audit-regex-for-redos.md)
- [Reference: `Strategy.ReDoSStrings`](../reference/regex-strategies.md#strategyredosstrings)
