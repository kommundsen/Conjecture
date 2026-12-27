# String strategies reference

The strategies for strings on `Strategy`. For strings that match a pattern, see [Regex strategies](regex-strategies.md).

## `Strategy.Strings`

```csharp
Strategy<string> Strategy.Strings(
    int minLength = 0,
    int maxLength = 20,
    int? minCodePoint = null,
    int? maxCodePoint = null)

Strategy<string> Strategy.Strings(
    string alphabet,
    int minLength = 0,
    int maxLength = 20)
```

Generates strings with length in `[minLength, maxLength]`.

| Parameter | Default | Description |
|---|---|---|
| `minLength` | `0` | Smallest `string.Length`. Must be ≥ 0 and ≤ `maxLength`. |
| `maxLength` | `20` | Largest `string.Length`. |
| `minCodePoint` | `null` | Minimum Unicode code point. When only `maxCodePoint` is given, it is 32 (space), or 0 if the maximum is lower. |
| `maxCodePoint` | `null` | Maximum Unicode code point. When only `minCodePoint` is given, it is 126 (`~`), or 0x10FFFF if the minimum is higher. |
| `alphabet` | | The characters that the strings can have. |

Without a code point or an alphabet, about half of the strings are printable ASCII, and the others also have letters of other languages and emoji, such as `é`, `ß`, `Ж`, `中` and `😀`, line breaks (`\n`, `\r`) and tabs. They shrink to printable ASCII when the failure doesn't need the others. When your code only takes text on one line, use [`StringCharacters.Printable`](#choose-the-characters-by-name).

```csharp
// 0–20 chars (default)
Strategy.Strings();

// 1–50 chars
Strategy.Strings(minLength: 1, maxLength: 50);

// Letters only
Strategy.Strings("abcdefghijklmnopqrstuvwxyz");

// Unicode range
Strategy.Strings(minCodePoint: 0, maxCodePoint: 0x10FFFF);
```

The lengths count `char`s, like `string.Length`. A character above U+FFFF, such as an emoji, takes two, so it counts twice. The strings are always valid: a character is never cut in half, and surrogates in the range are skipped.

### Choose the characters by name

```csharp
Strategy<string> Strategy.Strings(
    StringCharacters characters,
    int minLength = 0,
    int maxLength = 20)
```

| `StringCharacters` | The strings have |
|---|---|
| `Text` | The same as without it: printable ASCII, and in half of the strings also other letters, emoji, line breaks and tabs |
| `Printable` | The same as `Text`, without line breaks and tabs |
| `PrintableAscii` | Only printable ASCII, from space to `~` |
| `WithControl` | The same as `Text`, and in some of the strings also other control characters, such as `\0` and escape |

```csharp
// For a parser, a file format or a log that has to survive any text
Strategy.Strings(StringCharacters.WithControl);

// For a name or a title on one line
Strategy.Strings(StringCharacters.Printable);

Strategy.Strings(StringCharacters.PrintableAscii, minLength: 1, maxLength: 50);
```

With `WithControl`, a string shrinks to printable ASCII when the failure doesn't need a control character.

## `Strategy.IdentifierStrings`

```csharp
Strategy<string> Strategy.IdentifierStrings(
    int minPrefixLength = 1,
    int maxPrefixLength = 6,
    int minDigits = 1,
    int maxDigits = 4)
```

Generates identifier-like strings of the form `[a-z]+\d+` — a lowercase alphabetic prefix followed by a numeric suffix.

| Parameter | Default | Description |
|---|---|---|
| `minPrefixLength` | `1` | Minimum length of the alphabetic prefix. Must be ≥ 1. |
| `maxPrefixLength` | `6` | Maximum length of the alphabetic prefix. |
| `minDigits` | `1` | Minimum number of digits in the numeric suffix. Must be ≥ 1. |
| `maxDigits` | `4` | Maximum number of digits in the numeric suffix. |

```csharp
Strategy.IdentifierStrings();          // e.g. "abc123", "x9", "hello4567"
Strategy.IdentifierStrings(1, 3, 1, 2); // e.g. "ab12", "z7"
```

The numeric suffix shrinks toward smaller numbers, and the prefix shrinks toward shorter strings — so failing identifiers reduce to minimal forms like `"a0"`.

## `Strategy.NumericStrings`

```csharp
Strategy<string> Strategy.NumericStrings(
    int minDigits = 1,
    int maxDigits = 6,
    string? prefix = null,
    string? suffix = null)
```

Generates strings consisting entirely of digits, optionally wrapped with a fixed prefix and/or suffix.

| Parameter | Default | Description |
|---|---|---|
| `minDigits` | `1` | Minimum number of digit characters. Must be ≥ 1. |
| `maxDigits` | `6` | Maximum number of digit characters. |
| `prefix` | `null` | Fixed string prepended to the digits (e.g. `"ID-"`). |
| `suffix` | `null` | Fixed string appended to the digits (e.g. `"-US"`). |

```csharp
Strategy.NumericStrings();             // e.g. "4", "10293", "7"
Strategy.NumericStrings(4, 4);         // exactly 4 digits, e.g. "0042"
Strategy.NumericStrings(prefix: "ORD-"); // e.g. "ORD-123", "ORD-4"
Strategy.NumericStrings(prefix: "#", suffix: "!"); // e.g. "#42!"
```

The digit portion uses numeric-aware shrinking: it shrinks numerically (toward zero) rather than lexicographically. This means `"100"` shrinks to `"99"`, `"50"`, ..., `"1"`, `"0"` — not `"00"`, `"0"`.

## `Strategy.VersionStrings`

```csharp
Strategy<string> Strategy.VersionStrings(
    int maxMajor = 9,
    int maxMinor = 9,
    int maxPatch = 9)
```

Generates semantic version strings in `MAJOR.MINOR.PATCH` format.

| Parameter | Default | Description |
|---|---|---|
| `maxMajor` | `9` | Maximum value for the major version component. Must be ≥ 0. |
| `maxMinor` | `9` | Maximum value for the minor version component. Must be ≥ 0. |
| `maxPatch` | `9` | Maximum value for the patch version component. Must be ≥ 0. |

```csharp
Strategy.VersionStrings();           // e.g. "1.2.3", "0.0.1", "9.4.0"
Strategy.VersionStrings(99, 99, 99); // e.g. "12.0.47"
```

Each component shrinks independently toward zero. The smallest one is `"0.0.0"`.

## `Strategy.Runes`

```csharp
Strategy<Rune> Strategy.Runes()
Strategy<Rune> Strategy.Runes(Rune min, Rune max)
```

Generates `System.Text.Rune` values across the full Unicode scalar range (U+0000–U+10FFFF), excluding the UTF-16 surrogate range U+D800–U+DFFF (those are not valid scalars). The ranged overload accepts codepoint-inclusive bounds.

```csharp
Strategy.Runes();                                             // any scalar — covers BMP, supplementary planes, emoji
Strategy.Runes(new Rune(0x1F600), new Rune(0x1F64F));         // emoticon block U+1F600..U+1F64F
```

Shrinks toward U+0000 (or `min` when 0 is not in range). Use this when a property test must exercise full Unicode behaviour — surrogate pairs, supplementary planes, emoji — instead of being constrained to ASCII or the BMP.

## Choosing the right strategy

| Need | Strategy |
|---|---|
| Arbitrary text input | `Strategy.Strings()` |
| Text on one line | `Strategy.Strings(StringCharacters.Printable)` |
| Text with `\0` and other control characters | `Strategy.Strings(StringCharacters.WithControl)` |
| Printable ASCII only | `Strategy.Strings(StringCharacters.PrintableAscii)` |
| Domain-specific character set | `Strategy.Strings("abc")` |
| Code identifiers, variable names | `Strategy.IdentifierStrings()` |
| IDs, invoice numbers, codes | `Strategy.NumericStrings(prefix: "INV-")` |
| Version fields, semver parsing | `Strategy.VersionStrings()` |
| Single Unicode scalar (full range) | `Strategy.Runes()` |
| Text in a format of your own | `Strategy.Matching(pattern)` |
