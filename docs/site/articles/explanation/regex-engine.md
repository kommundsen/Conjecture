# How the regex strategies work

`Strategy.Matching` and `Strategy.NotMatching` generate strings that match (or do not match) a regular expression. This page
explains the key decisions behind the implementation: why Conjecture uses its own parser, how
generation produces shrinkable output, how lookaround is resolved, and when a filter fallback is used.

## Why a custom parser instead of reflection

.NET's `System.Text.RegularExpressions.Regex` compiles patterns into an internal `RegexTree`
object. Reflecting into `RegexTree` to recover the parse tree at runtime would work — but it
is an internal, unversioned API that has broken between major .NET releases. A strategy package
that reached into BCL internals would silently misgenerate or crash after a runtime upgrade.

Roslyn exposes a `RegexParser` as part of `Microsoft.CodeAnalysis.CSharp.Features`, but pulling
in that dependency would add the full Roslyn analyzer chain to every test project that uses
Conjecture — an unacceptable overhead.

Conjecture therefore ships its own recursive-descent parser. It produces a stable internal
AST from the pattern string, driven by the same spec as .NET's engine. Because the AST is fully
owned by Conjecture, it remains stable across .NET runtime versions and does not couple to any
analyzer toolchain.

> [!NOTE]
> The AST is an internal implementation detail — it is not part of the public API surface and
> may change between minor versions of Conjecture.

## Why IR-native shrinking works

Conjecture shrinks counterexamples by manipulating the **choice-sequence IR** — the sequence of
choices that were made while generating a value — rather than by manipulating the
generated value directly.

For regex generation, this means:

- A quantifier repetition count (`{m,n}`) is drawn as an integer from the IR. The existing
  `IntegerReduction` shrink pass reduces it toward `m` automatically — no regex-specific shrinker
  is needed.
- A character drawn from a class (`[a-f]`) is drawn as an index into the sorted codepoint list.
  The `LexMinimize` pass reduces the index toward zero, which corresponds to shrinking toward the
  smallest codepoint in the class.
- An alternation choice (`a|b|c`) is drawn as a branch index. The pass reduces it toward the
  first branch.

The practical result: a regex counterexample minimises to the shortest string using the simplest
characters in the leftmost alternation branch at the minimum repetition count — exactly the
minimal form a developer wants to read when diagnosing a failure.

This is the reason `Strategy.Strings().Where(r.IsMatch)` is an inferior alternative: the filter
accepts or rejects strings but cannot steer the choices toward the pattern, so the shrinker
cannot reduce the matching string at all. Shrinking with a filter-only approach produces output
that is only as minimal as the original random sample happened to be.

## How lookaround is resolved by intersection

Lookahead and lookbehind assertions (`(?=…)`, `(?!…)`, `(?<=…)`, `(?<!…)`) constrain a position
in the string without consuming characters. During generation, Conjecture resolves them by
**intersecting their character requirements with the character class of the adjacent node**.

For example, the pattern `\w(?=[a-f])` contains a `\w` node followed by a lookahead requiring
`[a-f]`. At generation time, the engine:

1. Computes the lookahead's required character set: `{a, b, c, d, e, f}`.
2. Intersects it with `\w`'s character class: `{a-z, A-Z, 0-9, _}`.
3. Draws the character from the intersection: `{a, b, c, d, e, f}`.

The lookahead is satisfied by construction — no post-hoc filtering is needed. The drawn character
still participates in the IR and shrinks normally toward `a`.

Negative lookahead (`(?!…)`) works analogously: the excluded set is subtracted from the adjacent
character class before drawing.

## When the filter fallback is used

Not all lookaround patterns can be resolved by intersection:

- A lookbehind that references a capturing group whose width varies across alternation branches
  cannot be statically resolved to a fixed character class.
- A lookahead that references a backreference (`(?=\1)`) depends on a value drawn earlier in the
  IR — the constraint cannot be evaluated until the backreference value is known.
- Variable-width lookbehind (`(?<=a+)`) involves a position scan that is not reducible to a
  single character-class intersection.

In these cases, Conjecture tries two other ways in turn: it generates the text of the lookaround as well, and puts it over the text
next to it, or the other way round. For `(?=ab)a`, the text of the lookahead is `ab`, and the `a` lies over its start, so the result
is `ab`.

Whatever way a text was made, `System.Text.RegularExpressions.Regex` checks it before your test gets it. If it doesn't match, Conjecture
tries again, up to 50 times, and also puts characters around the text, because `\b` only matches next to a letter. So every
text matches the pattern, also when the pattern uses a rare part of the syntax.

> [!WARNING]
> If no attempt gives a text that matches, that example is skipped. That is always so for a pattern that matches nothing, such as `a$b`.
> It can also happen when .NET needs more than a second to check a text, or when a pattern combines complex lookaround with a narrow
> character class. Simplify the lookaround or widen the adjacent character class to resolve this.

## Which syntax the parser knows

The parser reads patterns like .NET does, also where the syntax has surprises:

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

## Unicode categories and the ASCII default

Unicode category escapes (`\p{L}`, `\p{Lu}`, `\d`, `\w`, `\s`, etc.) match codepoint sets that
can span tens of thousands of entries across the BMP. Sampling the full range by default would
produce unreadable counterexamples and slow down shrinking — `\p{L}` would just as often generate
a Tibetan or Arabic letter as a Latin one, making failure reports hard to interpret.

By default, Conjecture samples only the ASCII subset of each category:

| Escape | Default (ASCII) | Full (`UnicodeCoverage.Full`) |
|---|---|---|
| `\p{L}` | `a-z`, `A-Z` | All Unicode letters |
| `\d` | `0-9` | All Unicode decimal digits |
| `\w` | `a-z`, `A-Z`, `0-9`, `_` | All Unicode word characters |
| `\s` | space, tab, `\r`, `\n` | All Unicode whitespace |

The same goes for parts that match nearly everything: `.`, `\D`, `\W`, `\S` and `[^a]` give printable ASCII. Only when nothing in ASCII matches does Conjecture use other characters. With `UnicodeCoverage.Full`, half of the strings are still ASCII, and the others have characters up to U+FFFF. An emoji such as `😀` comes after that and takes two `char`s, while a part of a .NET pattern such as `.` matches one, so patterns don't give it. Use [`Strategy.Strings()`](../reference/string-strategies.md) for emoji. With `RegexOptions.ECMAScript`, `\d`, `\w` and `\s` are ASCII only, like in .NET.

Use `RegexStrategyOptions { UnicodeCoverage = UnicodeCoverage.Full }` to opt in to the full range
when the property genuinely depends on non-ASCII behaviour — for example, testing a Unicode
normalisation pipeline or a multilingual text classifier.

## See also

- [How to test a regex validator](../how-to/test-regex-validator.md)
- [Reference: Regex strategies](../reference/regex-strategies.md)
- [Understanding shrinking](shrinking.md)
- [ADR-0054: Regex Strategy Design](https://github.com/kommundsen/Conjecture/blob/main/docs/decisions/0054-regex-strategy-design.md)
