# Understanding the example database

## The regression problem in property testing

Property tests run differently every time: each run generates fresh random inputs. This is good for exploration, but bad for regression detection. A test that fails with input `[2, 1]` on Monday might not rediscover that same failure on Tuesday — random generation might take thousands of runs to hit the same region again.

Traditional unit tests have no equivalent problem: you write the failing case as an `[Sample]`, and it runs forever. Property tests need something analogous.

## What the database stores

When a property test fails and is shrunk to a minimal counterexample, Conjecture saves the **byte buffer** that produced that counterexample to a SQLite database.

It does not store the counterexample value itself. The byte buffer is the underlying representation that the engine reads to produce the value through the strategy. Replaying the same buffer through the same strategy always produces the same value — that's the guarantee the database relies on.

Storing the buffer rather than the value has two advantages:
- **Compactness** — a byte buffer for a complex object is typically much smaller than a serialized representation of the object
- **Framework independence** — the buffer doesn't depend on any serialization format, namespace, or type structure

## What happens on subsequent runs

1. Before generating any new random examples, Conjecture reads all stored buffers for this test from the database
2. Each buffer is replayed through the current strategy
3. If any replayed input fails, the test fails immediately with the stored counterexample
4. If all replayed inputs pass (because you fixed the bug), Conjecture removes them and continues with fresh random generation

The database holds failures that are still open. To guard against a bug that comes back, add its input as a [`[Sample]`](../reference/attributes.md#sample), which runs every time.

## Why SQLite

The database is a single SQLite file per test project. SQLite was chosen because:
- **No server required** — the database is a plain file
- **Fast reads** — replaying stored examples is negligible overhead
- **Wide support** — every CI environment can read it

The schema is simple: test name hash, byte buffer, and timestamp. The test name is hashed to avoid path-length issues with fully qualified names.

## The version control question

Whether to commit the database is a team decision with genuine tradeoffs:

**Commit it** — CI and teammates replay the failures that are still open. By default the database is in the output folder, so [move it to the project folder](../how-to/manage-example-database.md#configure-the-database-path) first.

**Ignore it** — Each developer and CI run starts fresh. The downside: a failure that one developer found may take others many runs to find.

## Interaction with seeds

The database and the `Seed` setting are independent:

- A pinned `Seed` replays a specific failure via PRNG replay — the same buffer, the same value
- The database stores the buffer directly and replays it without the PRNG

When you fix a bug and remove the `Seed`, the next run replays the stored buffer to check the fix, and then removes it.

## See also

- [How to manage the example database](../how-to/manage-example-database.md) — configuration and version control options
- [Reference: Settings](../reference/settings.md) — `UseDatabase`, `DatabasePath`
- [How to reproduce a failure](../how-to/reproduce-a-failure.md) — seed-based reproduction
