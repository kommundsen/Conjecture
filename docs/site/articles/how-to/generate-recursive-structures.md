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

Keep `baseCase` among the choices, and put it first. Without it, every branch goes down to the same depth. `1 + 2 * 3` is then never generated, and a failure that needs two levels shrinks to four literals instead of three.

## Get fewer single leaves

In the example above, about 4 of 10 values are a single literal: the depth is 0 in one of six examples, and `OneOf` picks `baseCase` in a third of the others. Weights give larger values. With these, it's about 1 in 4:

```csharp
Strategy<Expr> largerExprs = Strategy.Recursive<Expr>(
    baseCase,
    self => Strategy.OneOf(
        (1, baseCase),
        (4, Strategy.Tuples(self, self).Select(t => (Expr)new Add(t.Item1, t.Item2))),
        (4, Strategy.Tuples(self, self).Select(t => (Expr)new Mul(t.Item1, t.Item2)))));
```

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

## Example: code with types and variables

Sometimes the choices depend on where a value goes. In a small language, a condition must be a Boolean, and code can only use variables that are declared around it. `Strategy.Recursive` can't pass that on. Write a method that takes it as parameters and calls itself:

```csharp
using System.Collections.Immutable;

public enum TermType { Number, Boolean }

public abstract record Term;
public sealed record Number(int Value) : Term;
public sealed record Truth(bool Value) : Term;
public sealed record Variable(string Name, TermType Type) : Term;
public sealed record IsLess(Term Left, Term Right) : Term;
public sealed record Let(Variable Variable, Term Value, Term Body) : Term;

private static Strategy<Term> Terms(TermType type, ImmutableList<Variable> scope, int depth)
{
    List<Strategy<Term>> options =
    [
        type == TermType.Number
            ? Strategy.Integers<int>(0, 100).Select(n => (Term)new Number(n))
            : Strategy.Booleans().Select(b => (Term)new Truth(b)),
    ];

    Term[] variables = [.. scope.Where(v => v.Type == type)];
    if (variables.Length > 0)
    {
        options.Add(Strategy.ElementOf(variables));
    }

    if (depth > 0)
    {
        options.Add(Strategy.Compose<Term>(ctx =>
        {
            Variable variable = new($"x{scope.Count}", ctx.Generate(Strategy.Enums<TermType>()));
            Term value = ctx.Generate(Terms(variable.Type, scope, depth - 1));
            Term body = ctx.Generate(Terms(type, scope.Add(variable), depth - 1));
            return new Let(variable, value, body);
        }));
    }

    if (depth > 0 && type == TermType.Boolean)
    {
        options.Add(Strategy.Compose<Term>(ctx => new IsLess(
            ctx.Generate(Terms(TermType.Number, scope, depth - 1)),
            ctx.Generate(Terms(TermType.Number, scope, depth - 1)))));
    }

    return Strategy.OneOf([.. options]);
}

Strategy<Term> programs = Terms(TermType.Number, [], depth: 4);
```

Each call lists what fits: a literal, the variables of the right type, and larger terms while there is depth left. Every generated term is then valid, so the test needs no filter. To test that your code rejects wrong ones, [change one part of a valid term](test-with-almost-valid-values.md).

- Put the simplest option first, because failures shrink towards it.
- Call the method inside `Strategy.Compose`. It then only runs for the options that are picked. Outside, each call builds the strategies for all levels below it.

## Build the value in a method of your own

You can also pass the context of `Strategy.Compose` to a method that calls itself. Let the method make its value with `ctx.Generate` and a body, and use the context of that body, here `inner`, for everything in it:

```csharp
private static Expr Make(IGenerationContext ctx, int depth) =>
    ctx.Generate<Expr>(inner => inner.Generate(Strategy.Booleans()) && depth > 0
        ? new Add(Make(inner, depth - 1), Make(inner, depth - 1))
        : new Literal(inner.Generate(Strategy.Integers<int>(0, 100))));

Strategy<Expr> sums = Strategy.Compose(ctx => Make(ctx, depth: 5));
```

Draw the choice before you check the depth, as `Make` does. Every node then has the same choices, also the deepest ones, so a failure shrinks more reliably.

Each call of `Make` then has a strategy of its own. Without `ctx.Generate`, the test would get the same values, but failures would often stay larger. Conjecture would see the whole tree as one value, and couldn't [replace it with a part of it](../explanation/shrinking.md#what-values-shrink-to). The analyzer warns about this with [CON121](../reference/analyzers.md#con121-inner-value-without-a-strategy-of-its-own).

`ctx.Generate(body)` is short for `ctx.Generate(Strategy.Compose(body))`, and needs Conjecture 1.2.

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
