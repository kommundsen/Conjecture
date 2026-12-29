# How the regex strategies work

`Strategy.Matching` generates strings that match a regular expression, and `Strategy.NotMatching` strings that don't.

## Why not filter random text?

`Strategy.Strings().Where(regex.IsMatch)` almost never finds a string that matches. So Conjecture reads the pattern, and generates each part of it: a number of repetitions, a character of a class, or one side of a `|`.

These are simple choices, so [shrinking](shrinking.md) works as for other values. A failure ends with few repetitions, the first characters of each class and the first side of each `|`.

## Why a parser of its own

.NET doesn't let other code see its parsed patterns. The type is internal, and can change with each version. The parser in Roslyn would add a large dependency to your test project.

## Lookahead and lookbehind

A lookahead such as `(?=[a-f])` says what must come next, without being a part of the match. Conjecture works out which characters it needs or forbids, and uses that for the text next to it.

That isn't always enough, for example for `(?<=a+)` or `(?=\1)`. Conjecture then generates the text of the lookaround as well, and puts it over the text next to it, or the other way round. For `(?=ab)a`, the result is `ab`.

## Every string is checked

.NET's `Regex` checks each string before your test gets it. If it doesn't match, Conjecture tries again, up to 50 times. It also puts characters around the string, because `\b` only matches next to a letter.

> [!WARNING]
> If no attempt matches, the example is skipped. This always happens for a pattern that matches nothing, such as `a$b`. It can also happen when .NET needs more than a second to check a string, or with complex lookarounds. Simplify the lookaround, or allow more characters next to it.

## Which syntax the parser knows

The parser reads patterns like .NET does, also in cases that may surprise you:

| Pattern | Meaning |
|---|---|
| `a{` and `a{,2}` | A brace that doesn't start a repetition stands for itself |
| `[]a]` | A bracket at the start of a class stands for itself |
| `[a-z-[aeiou]]` | A class without the characters of another one |
| `(?i)`, `(?x-s: )` | Options from there to the end of the group, or for one group |
| `(?<name> )`, `(?'name' )` | Groups with a name, which get their numbers after the others |
| `\k<name>`, `\k'name'`, `\12` | The text of a group. Without a group 12, `\12` is a character in octal digits |
| `(?(1)yes\|no)` | A choice that depends on a group or on a test |
| `(?> )`, `(?<open-close> )` | Generated like other groups, and left to the check |

## ASCII by default

`\p{L}` matches tens of thousands of letters. If Conjecture used them all, most failures would be hard to read. So by default it only uses ASCII:

| Escape | Default (ASCII) | Full (`UnicodeCoverage.Full`) |
|---|---|---|
| `\p{L}` | `a-z`, `A-Z` | All Unicode letters |
| `\d` | `0-9` | All Unicode decimal digits |
| `\w` | `a-z`, `A-Z`, `0-9`, `_` | All Unicode word characters |
| `\s` | space, tab, `\r`, `\n` | All Unicode whitespace |

The same goes for `.`, `\D`, `\W`, `\S` and `[^a]`. Other characters are only used when nothing in ASCII matches.

With `new RegexStrategyOptions { UnicodeCoverage = UnicodeCoverage.Full }`, half of the strings have characters up to U+FFFF. Use it when your code must handle other languages. There are no emoji such as `😀`, because they take two `char`s and a part of a .NET pattern matches one. Use [`Strategy.Strings()`](../reference/string-strategies.md) for those. With `RegexOptions.ECMAScript`, `\d`, `\w` and `\s` are always ASCII, as in .NET.

## See also

- [How to test a regex validator](../how-to/test-regex-validator.md)
- [Reference: Regex strategies](../reference/regex-strategies.md)
