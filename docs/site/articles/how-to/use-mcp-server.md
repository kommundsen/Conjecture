# How to use the MCP server

`Conjecture.Mcp` is a [Model Context Protocol](https://modelcontextprotocol.io) server that exposes Conjecture's API to AI assistants (Claude, Copilot, Cursor, etc.).

## Install

```bash
dotnet tool install --global Conjecture.Mcp
```

Add it to your `.mcp.json`:

```json
{
  "mcpServers": {
    "conjecture": {
      "type": "stdio",
      "command": "conjecture-mcp"
    }
  }
}
```

## Tools

### `suggest-strategy`

Recommends the right `Strategy.*` factory for a given C# type name.

| Input | Suggestion |
|---|---|
| `int` | `Strategy.Integers<int>()` |
| `string` | `Strategy.Strings()` |
| `List<bool>` | `Strategy.Lists(Strategy.Booleans())` |
| `IReadOnlySet<int>` | `Strategy.Sets(Strategy.Integers<int>())` |
| `IReadOnlyDictionary<string, int>` | `Strategy.Dictionaries(Strategy.Strings(), Strategy.Integers<int>())` |
| `int?` | `Strategy.Nullable(Strategy.Integers<int>())` |
| `(int, string)` | `Strategy.Tuples(Strategy.Integers<int>(), Strategy.Strings())` |
| `Guid` | `Strategy.Guids()` |
| `MyRecord` | Options: `Strategy.Compose`, `[Arbitrary]`, `Strategy.Enums`, `Strategy.SampledFrom`, `.Select` |

### `scaffold-property-test`

Generates a `[Property]` test skeleton from a C# method signature. Supports `xunit` (default), `xunit-v3`, `nunit`, and `mstest`.

Given `public static int Add(int a, int b)`:

# [xUnit v2](#tab/xunit-v2)

```csharp
using Conjecture.Core;
using Conjecture.Xunit;
using Xunit;

public class AddPropertyTests
{
    [Property]
    public void Add_SatisfiesProperty(int a, int b)
    {
        // Act
        // var result = Add(a, b);

        // Assert
        // Assert.True(result >= 0);
    }
}
```

# [xUnit v3](#tab/xunit-v3)

```csharp
using Conjecture.Core;
using Conjecture.Xunit.V3;
using Xunit;

public class AddPropertyTests
{
    [Property]
    public void Add_SatisfiesProperty(int a, int b)
    {
        // Act
        // var result = Add(a, b);

        // Assert
        // Assert.True(result >= 0);
    }
}
```

# [NUnit](#tab/nunit)

```csharp
using Conjecture.Core;
using NUnit.Framework;
using PropertyAttribute = Conjecture.NUnit.PropertyAttribute;

public class AddPropertyTests
{
    [Property]
    public void Add_SatisfiesProperty(int a, int b)
    {
        // Act
        // var result = Add(a, b);

        // Assert
        // Assert.That(result >= 0, Is.True);
    }
}
```

# [MSTest](#tab/mstest)

```csharp
using Conjecture.Core;
using Conjecture.MSTest;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class AddPropertyTests
{
    [Property]
    public void Add_SatisfiesProperty(int a, int b)
    {
        // Act
        // var result = Add(a, b);

        // Assert
        // Assert.IsTrue(result >= 0);
    }
}
```

***

### `explain-shrink-output`

Parses a Conjecture test failure message and returns a structured explanation:

- How many examples were tried and how many shrink steps occurred
- The minimal counterexample with each parameter labelled
- The original unshrunk input for comparison
- A `[Property(Seed = 0x...)]` snippet to reproduce the failure deterministically

## API reference resources

Eight read-only resources are available at `conjecture://api/*`:

| URI | Contents |
|---|---|
| `conjecture://api/strategies` | All `Strategy.*` factory methods and LINQ combinators |
| `conjecture://api/settings` | `ConjectureSettings`, `ConjectureSettingsAttribute`, and configuration options |
| `conjecture://api/state-machines` | `IStateMachine<TState,TCommand>`, `StateMachineRun`, and `Strategy.StateMachine` |
| `conjecture://api/shrinking` | How Conjecture finds minimal counterexamples |
| `conjecture://api/assumptions` | `Assume.That()`, `IGeneratorContext.Assume()`, and `UnsatisfiedAssumptionException` |
| `conjecture://api/attributes` | `[Property]`, `[Example]`, `[From<T>]`, `[FromMethod]`, `[ConjectureSettings]` |
| `conjecture://api/targeted-testing` | `Target.Maximize`, `Target.Minimize`, `IGeneratorContext.Target`, and targeting settings |
| `conjecture://api/recursive-strategies` | `Strategy.Recursive<T>` for tree-shaped and self-referential types |
