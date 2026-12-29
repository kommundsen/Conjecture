# 0085. Damage JSON and keep it valid

**Date:** 2026-12-29
**Status:** Accepted

## Context

About 90% of the JSON files from `Strategy.DamagedFiles` (ADR 0083) were only syntax errors. The JSON reader finds those, so they say little about the code that uses what was read. The bugs there come from JSON that is valid but unexpected: a missing property, `null`, another type or a number that is too large.

Four ways to damage JSON were compared on 15 pieces of code that read JSON, 4 written for the trial and 11 from libraries. The numbers are the different places that threw an unexpected exception, added up, on average for two seeds. Two more libraries threw none at all:

| | 100 examples | 1,000 examples |
|---|---|---|
| Bytes changed, as before | 26 | 56 |
| Bytes changed, only files that are still valid JSON | 45 | 62 |
| Recipe of 15 lines with `JsonNode` | 43 | 59 |
| This decision | 74 | 105 |

The runs for one library had 200 examples at most, because it is slow.

## Decision

`Strategy.DamagedFiles` recognizes a valid file that is a JSON object or array. Three in four of its damaged files then get changes that keep the JSON valid. The others get changes to their bytes, as other files do.

- **No new method.** Tests that damage JSON files find more without a change, and nobody has to choose between two strategies.
- **The changes edit the text of the file,** not a tree of nodes. So a property can come twice, which `JsonNode` can't hold, and the rest of the file stays as it was. Comments and trailing commas are fine too.
- **New values are the ones that break code:** `null`, other types, a number in quotes, limits of `int`, `long` and `double`, empty text, and half of an emoji, which is valid JSON but not a valid string.
- **A failure shows the path,** as `JsonException` does, such as `$.lines[0].price removed`.
- **A damaged file has either kind of changes, not both.** A changed byte would hide the other changes behind a syntax error.

## Consequences

- A seed gives other damaged JSON files than before.
- Code that needs only valid JSON filters with `Where`, which drops one file in four.
- Each change reads the whole file again. That takes about 10 microseconds for a small file and 25 milliseconds for one of 800 KB.
- Several JSON values after each other, as in JSON Lines, count as an ordinary file.

## Alternatives Considered

- **A recipe in the docs.** It found little more than half as much, and its failures show the whole file instead of the change.
- **A method of its own, such as `Strategy.DamagedJson`.** It would find the same, but only for those who know about it.
- **Only valid JSON.** Code that reads JSON by hand, or catches the wrong exception for a syntax error, needs the other files.
- **The same for XML and other formats.** Nobody has asked for it, and each format needs its own changes.
