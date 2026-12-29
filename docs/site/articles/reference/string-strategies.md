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

Generates strings of `minLength` to `maxLength` characters.

| Parameter | Default | Description |
|---|---|---|
| `minLength` | `0` | Smallest `string.Length`. Must be ≥ 0 and ≤ `maxLength`. |
| `maxLength` | `20` | Largest `string.Length`. |
| `minCodePoint` | `null` | Lowest Unicode code point. When only `maxCodePoint` is given, it is 32 (space), or 0 if the maximum is lower. |
| `maxCodePoint` | `null` | Highest Unicode code point. When only `minCodePoint` is given, it is 126 (`~`), or 0x10FFFF if the minimum is higher. |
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

Generates lowercase letters followed by digits, such as `abc123`.

| Parameter | Default | Description |
|---|---|---|
| `minPrefixLength` | `1` | Fewest letters. Must be ≥ 1. |
| `maxPrefixLength` | `6` | Most letters. |
| `minDigits` | `1` | Fewest digits. Must be ≥ 1. |
| `maxDigits` | `4` | Most digits. |

```csharp
Strategy.IdentifierStrings();          // e.g. "abc123", "x9", "hello4567"
Strategy.IdentifierStrings(1, 3, 1, 2); // e.g. "ab12", "z7"
```

Shrinks toward fewer letters and a smaller number, such as `"a0"`.

## `Strategy.NumericStrings`

```csharp
Strategy<string> Strategy.NumericStrings(
    int minDigits = 1,
    int maxDigits = 6,
    string? prefix = null,
    string? suffix = null)
```

Generates digits, with a fixed text before or after them if you want.

| Parameter | Default | Description |
|---|---|---|
| `minDigits` | `1` | Fewest digits. Must be ≥ 1. |
| `maxDigits` | `6` | Most digits. |
| `prefix` | `null` | Text before the digits, such as `"ID-"`. |
| `suffix` | `null` | Text after the digits, such as `"-US"`. |

```csharp
Strategy.NumericStrings();             // e.g. "4", "10293", "7"
Strategy.NumericStrings(4, 4);         // exactly 4 digits, e.g. "0042"
Strategy.NumericStrings(prefix: "ORD-"); // e.g. "ORD-123", "ORD-4"
Strategy.NumericStrings(prefix: "#", suffix: "!"); // e.g. "#42!"
```

The digits shrink as a number, toward zero.

## `Strategy.VersionStrings`

```csharp
Strategy<string> Strategy.VersionStrings(
    int maxMajor = 9,
    int maxMinor = 9,
    int maxPatch = 9)
```

Generates version numbers such as `1.2.3`.

| Parameter | Default | Description |
|---|---|---|
| `maxMajor` | `9` | Highest major version. Must be ≥ 0. |
| `maxMinor` | `9` | Highest minor version. Must be ≥ 0. |
| `maxPatch` | `9` | Highest patch version. Must be ≥ 0. |

```csharp
Strategy.VersionStrings();           // e.g. "1.2.3", "0.0.1", "9.4.0"
Strategy.VersionStrings(99, 99, 99); // e.g. "12.0.47"
```

Shrinks toward `"0.0.0"`.

## `Strategy.Runes`

```csharp
Strategy<Rune> Strategy.Runes()
Strategy<Rune> Strategy.Runes(Rune min, Rune max)
```

Generates any Unicode character as a `System.Text.Rune`, or one from `min` to `max`.

```csharp
Strategy.Runes();                                             // any character
Strategy.Runes(new Rune(0x1F600), new Rune(0x1F64F));         // emoji faces
```

Shrinks toward U+0000, or `min`.

## Which one to use

| Need | Strategy |
|---|---|
| Any text | `Strategy.Strings()` |
| Text on one line | `Strategy.Strings(StringCharacters.Printable)` |
| Text with `\0` and other control characters | `Strategy.Strings(StringCharacters.WithControl)` |
| Printable ASCII only | `Strategy.Strings(StringCharacters.PrintableAscii)` |
| Only some characters | `Strategy.Strings("abc")` |
| Names such as `abc123` | `Strategy.IdentifierStrings()` |
| IDs and invoice numbers | `Strategy.NumericStrings(prefix: "INV-")` |
| Version numbers | `Strategy.VersionStrings()` |
| One Unicode character | `Strategy.Runes()` |
| Text in a format of your own | `Strategy.Matching(pattern)` |
