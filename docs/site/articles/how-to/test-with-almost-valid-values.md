# How to test a checker with almost valid values

Some code decides whether a value is allowed: a validator, a type checker or a policy. Random valid values show that it accepts what it should. They can't show that it forgets to check something, because nothing in them is wrong. Entirely random values rarely help either, because the first check rejects them.

Take a valid value instead, and change one part of it. For a file, [`Strategy.DamagedFiles`](test-damaged-files.md) does that. For your own types, write the change yourself, as on this page.

## Example: a checker for formulas

In this app, users write formulas. `Check` says which type a formula gives, and rejects wrong ones. `Run` relies on that:

```csharp
public enum ResultType { Number, Boolean }

public abstract record Formula;
public sealed record Number(int Value) : Formula;
public sealed record IsLess(Formula Left, Formula Right) : Formula;
public sealed record If(Formula Condition, Formula Then, Formula Else) : Formula;

public static class Formulas
{
    public static ResultType Check(Formula formula)
    {
        switch (formula)
        {
            case Number:
                return ResultType.Number;
            case IsLess less:
                Expect(less.Left, ResultType.Number);
                Expect(less.Right, ResultType.Number);
                return ResultType.Boolean;
            case If choice:
                Expect(choice.Condition, ResultType.Boolean);
                return Check(choice.Then);
            default:
                throw new NotSupportedException();
        }
    }

    public static object Run(Formula formula)
    {
        return formula switch
        {
            Number number => number.Value,
            IsLess less => (int)Run(less.Left) < (int)Run(less.Right),
            If choice => (bool)Run(choice.Condition) ? Run(choice.Then) : Run(choice.Else),
            _ => throw new NotSupportedException(),
        };
    }

    private static void Expect(Formula formula, ResultType type)
    {
        if (Check(formula) != type)
        {
            throw new FormatException($"{formula} isn't a {type}.");
        }
    }
}
```

`Check` has a bug. It never looks at `Else`, so it accepts a formula that gives a number or a Boolean, depending on the condition. A test with valid formulas passes.

## Change one part

`Valid` makes correct formulas. [How to generate recursive structures](generate-recursive-structures.md#example-code-with-types-and-variables) explains such a method. `ChangeOnePart` walks to a random part and puts something else there, of any type:

```csharp
public class FormulaTests
{
    private static Strategy<Formula> Valid(ResultType type, int depth = 3)
    {
        Strategy<Formula> simple = type == ResultType.Number
            ? Strategy.Integers<int>(0, 9).Select(n => (Formula)new Number(n))
            : Strategy.Constant<Formula>(new IsLess(new Number(1), new Number(2)));
        if (depth == 0)
        {
            return simple;
        }

        Strategy<Formula> choice = Strategy.Compose<Formula>(ctx => new If(
            ctx.Generate(Valid(ResultType.Boolean, depth - 1)),
            ctx.Generate(Valid(type, depth - 1)),
            ctx.Generate(Valid(type, depth - 1))));
        if (type == ResultType.Number)
        {
            return Strategy.OneOf(simple, choice);
        }

        return Strategy.OneOf(simple, choice, Strategy.Compose<Formula>(ctx => new IsLess(
            ctx.Generate(Valid(ResultType.Number, depth - 1)),
            ctx.Generate(Valid(ResultType.Number, depth - 1)))));
    }

    private static Strategy<Formula> AlmostValid()
    {
        return Strategy.Compose(ctx =>
            ChangeOnePart(ctx, ctx.Generate(Valid(ctx.Generate(Strategy.Enums<ResultType>())))));
    }

    private static Formula ChangeOnePart(IGenerationContext ctx, Formula formula)
    {
        // 0 changes this part, and the others go into one of the parts inside
        return (formula, ctx.Generate(Strategy.Integers<int>(0, 3))) switch
        {
            (IsLess less, 1) => less with { Left = ChangeOnePart(ctx, less.Left) },
            (IsLess less, 2) => less with { Right = ChangeOnePart(ctx, less.Right) },
            (If choice, 1) => choice with { Condition = ChangeOnePart(ctx, choice.Condition) },
            (If choice, 2) => choice with { Then = ChangeOnePart(ctx, choice.Then) },
            (If choice, 3) => choice with { Else = ChangeOnePart(ctx, choice.Else) },
            _ => ctx.Generate(Valid(ctx.Generate(Strategy.Enums<ResultType>()), depth: 0)),
        };
    }

    [PropertyTest(MaxExamples = 1000)]
    public void Check_AcceptedFormula_Runs([FromMethod(nameof(AlmostValid))] Formula formula)
    {
        ResultType type;
        try
        {
            type = Formulas.Check(formula);
        }
        catch (FormatException)
        {
            Property.Label("accepted", false);
            return;
        }

        Property.Label("accepted", true);
        var result = Formulas.Run(formula);
        Assert.Equal(type == ResultType.Number, result is int);
    }
}
```

The test fails with this formula, and also finds longer ones where `Run` throws an `InvalidCastException`:

```text
formula = If { Condition = IsLess { Left = Number { Value = 0 }, Right = Number { Value = 0 } }, Then = IsLess { Left = Number { Value = 1 }, Right = Number { Value = 2 } }, Else = Number { Value = 0 } }
Assert.Equal() Failure: Values differ
Expected: False
Actual:   True
```

The fix is to check `Else` too:

```diff
 case If choice:
     Expect(choice.Condition, ResultType.Boolean);
-    return Check(choice.Then);
+    var type = Check(choice.Then);
+    Expect(choice.Else, type);
+    return type;
```

## Decide what is a wrong answer

A changed value can still be valid. Here, `Check` rightly accepts about three in four. So the test can't demand that every changed value is rejected. These are ways to judge the answer without asking the checker:

- Use the accepted value, as above. What the checker promises must then be true. `Run` may not throw, and the result has the type that `Check` gave.
- Work out in another way what was accepted. When a theorem prover accepts a changed proof, calculate its statement for small numbers. If it's false for one of them, the prover is wrong.
- Ask another implementation, such as an older version or another library. [`Property.ForAllEqual`](compare-old-and-new-code.md) compares two.
- Only make changes that are always wrong, such as a total that is one too high. Then every changed value must be rejected.

## Make sure that it finds something

- Start from values that use every rule of the checker. Without an `If` in the valid formulas, the test above can't find the bug. Add a small valid value by hand for each rule that random ones rarely reach.
- Change one part only. With several changes, another check often rejects the value first, and hides the one that is missing.
- Look at the share of `accepted` in the [summary](see-what-was-tested.md). If nearly everything is rejected, the changes are too large, or the valid values aren't valid.
- Remove a check from your code, and see whether the test fails. Put it back afterwards.

## See also

- [How to test damaged files](test-damaged-files.md)
- [How to generate recursive structures](generate-recursive-structures.md)
- [How to compare old and new code](compare-old-and-new-code.md)
