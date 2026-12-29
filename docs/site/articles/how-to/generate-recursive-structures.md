# How to generate recursive structures

Use `Strategy.Recursive` for types that contain themselves, such as trees, expressions and JSON. For your own types, you often don't need it: a [test parameter](use-source-generators.md) of such a type gets values of up to 5 levels.

```csharp
Strategy<T> Strategy.Recursive<T>(
    Strategy<T> baseCase,
    Func<Strategy<T>, Strategy<T>> recursive,
    int maxDepth = 5)
```

| Parameter | Meaning |
|---|---|
| `baseCase` | Strategy for leaf nodes (depth 0). Used when the target depth is exhausted. |
| `recursive` | Function that receives a `self` strategy and returns a strategy for non-leaf nodes. `self` recurses at depth − 1. |
| `maxDepth` | Maximum recursion depth. Generated values have depth in `[0, maxDepth]`. Must be ≥ 0. |

## Example: expressions

```csharp
public abstract class Expr { }
public sealed class Literal(int value) : Expr { public int Value { get; } = value; }
public sealed class Add(Expr left, Expr right) : Expr { public Expr Left { get; } = left; public Expr Right { get; } = right; }
public sealed class Mul(Expr left, Expr right) : Expr { public Expr Left { get; } = left; public Expr Right { get; } = right; }

Strategy<Expr> baseCase = Strategy.Integers<int>(0, 100)
    .Select(n => (Expr)new Literal(n));

Strategy<Expr> exprStrategy = Strategy.Recursive<Expr>(
    baseCase,
    self => Strategy.OneOf(
        baseCase,
        Strategy.Tuples(self, self).Select(t => (Expr)new Add(t.Item1, t.Item2)),
        Strategy.Tuples(self, self).Select(t => (Expr)new Mul(t.Item1, t.Item2))),
    maxDepth: 5);
```

A failure shrinks to fewer levels and simpler values, often to one or two levels.

## Example: JSON

```csharp
public abstract class JsonValue { }
public sealed class JNull : JsonValue { }
public sealed class JBool(bool value) : JsonValue { public bool Value { get; } = value; }
public sealed class JNumber(double value) : JsonValue { public double Value { get; } = value; }
public sealed class JString(string value) : JsonValue { public string Value { get; } = value; }
public sealed class JArray(IReadOnlyList<JsonValue> items) : JsonValue { public IReadOnlyList<JsonValue> Items { get; } = items; }
public sealed class JObject(IReadOnlyDictionary<string, JsonValue> props) : JsonValue
{
    public IReadOnlyDictionary<string, JsonValue> Properties { get; } = props;
}

private static readonly Strategy<JsonValue> ScalarStrategy = Strategy.OneOf<JsonValue>(
    Strategy.Constant<JsonValue>(new JNull()),
    Strategy.Booleans().Select(b => (JsonValue)new JBool(b)),
    Strategy.Doubles(-1000, 1000).Select(d => (JsonValue)new JNumber(d)),
    Strategy.Strings(0, 10).Select(s => (JsonValue)new JString(s)));

private static Strategy<JsonValue> JsonStrategy(int maxDepth) =>
    Strategy.Recursive<JsonValue>(
        ScalarStrategy,
        self => Strategy.OneOf<JsonValue>(
            ScalarStrategy,
            Strategy.Lists(self, 0, 5).Select(items => (JsonValue)new JArray(items)),
            Strategy.Dictionaries(Strategy.Strings(1, 8), self, 0, 3)
                .Select(d => (JsonValue)new JObject(d))),
        maxDepth);
```

## Limit the depth

Each example gets a depth from 0 to `maxDepth`. With 0, only `baseCase` is used:

```csharp
// Always a leaf
Strategy<Expr> leaves = Strategy.Recursive<Expr>(baseCase, self => baseCase, maxDepth: 0);

// Up to 3 levels deep
Strategy<Expr> shallow = Strategy.Recursive<Expr>(baseCase, self => ..., maxDepth: 3);
```

A depth of up to 20 is safe. Much deeper values can fill the stack.

## Combine it

The result works like any other strategy:

```csharp
// Filter
Strategy<Expr> positiveExpr = exprStrategy.Where(e => Eval(e) > 0);

// Project
Strategy<int> depthStrategy = exprStrategy.Select(ExprDepth);

// Inside Strategy.Compose
var strategy = Strategy.Compose(ctx =>
{
    Expr expr = ctx.Generate(exprStrategy);
    return ExprDepth(expr);
});
```
