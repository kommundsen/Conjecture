# How to manage the example database

Conjecture can persist failing test inputs in a local SQLite database, ensuring known failures are always re-checked on subsequent runs.

> [!NOTE]
> For background on why the database exists and what it stores internally, see [Understanding the example database](../explanation/example-database.md).

## How it works

1. A `[PropertyTest]` test fails with some input
2. Conjecture saves the failing byte buffer to the database
3. On the next run, stored examples are replayed **before** generating new random inputs
4. If none of them fails anymore, Conjecture removes them and generates new inputs

To keep an input as a permanent regression test, add it as a [`[Sample]`](../reference/attributes.md#sample).

## Configure the database path

The default path is `.conjecture/examples/`. Override it for the assembly:

```csharp
[assembly: ConjectureSettings(DatabasePath = ".test-data/conjecture/")]
```

A relative path starts at the working directory of the test run. With `dotnet test` that is the output folder of the test project, such as `bin/Debug/net10.0/`, so the database is gone after a clean build. To keep it in the project folder, go up from there:

```csharp
[assembly: ConjectureSettings(DatabasePath = "../../../.conjecture/examples/")]
```

## Disable the database

**Globally** — for CI or stateless test runs:

```csharp
[assembly: ConjectureSettings(UseDatabase = false)]
```

**Per-test:**

```csharp
[PropertyTest(UseDatabase = false)]
public bool Stateless_test(int value) => ...;
```

**CI only:**

```csharp
#if CI
[assembly: ConjectureSettings(UseDatabase = false)]
#endif
```

## Version control options

### Option A: Commit the database

Keep the database in the project folder, as shown above, and add it to your repo. CI and your team then replay the failures that are still open.

### Option B: Ignore the database

Add to `.gitignore`:

```gitignore
.conjecture/
```

Each developer and CI run starts fresh. Good for projects that want stateless, independent test runs.

### Option C: CI-only disable

Keep the database locally, disable in CI via an environment variable and a conditional directive (see above).

## Settings reference

| Setting | Type | Default | Description |
|---|---|---|---|
| `UseDatabase` | `bool` | `true` | Enable/disable database persistence |
| `DatabasePath` | `string` | `".conjecture/examples/"` | Directory for database files |

See [Reference: Settings](../reference/settings.md) for the full settings table.
