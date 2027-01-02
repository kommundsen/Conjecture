---
name: conjecture-write-properties
description: >
  Finds what is worth testing in existing C# code and writes property tests for it with Conjecture ([PropertyTest], Strategy,
  Property.ForAll). Use when asked for property tests or tests with random input, or to test code more thoroughly in a project
  that references Conjecture.Xunit.V3, Conjecture.NUnit or Conjecture.MSTest.
---

# Write properties with Conjecture

A property is a rule that must hold for every input. A good one fails when the code is wrong, and doesn't repeat the code.

## 1. Look around

- Read the code under test, its callers and its tests. Comments, docs and names say what it promises.
- Read the properties that the project already has. Follow their style and reuse their strategies.
- Run the tests once, so that you know which ones failed before you started.

## 2. Choose the rules

Write down what would hurt users if it broke. Then look for a rule that notices it:

| The code | A rule | Use |
|---|---|---|
| Writes and reads back | Reading what was written gives the same value | `[PropertyTest]` |
| Has a slow but simple answer, or an old version | Both give the same | `Property.ForAllEqual` |
| Parses or validates | Accepts what you build valid, rejects it with one part changed, and throws only what it documents | `[PropertyTest]` |
| Calculates, sorts, merges, splits | The total, the order, the items or the limits are right | `[PropertyTest]` |
| Cleans up or normalizes | A second time changes nothing | `[PropertyTest]` |
| Gives an answer that is easy to check | Check the answer, such as putting a solution into the equation | `[PropertyTest]` |
| Has its own `Equals`, `CompareTo` or `Parse` | The rules of the .NET interfaces | `Property.ForAllInterfaceRules` |
| Keeps state | It answers like a simple model after any commands | `IStateMachine<TState, TCommand>` |
| Writes text for people, such as a message or a report | The facts are in it: read the numbers and names back from the text and compare them with the input. Brackets and quotes match, and nothing says `null` or a type name | `[PropertyTest]` |
| Is used from several threads | The answers fit some order of the calls | `Property.ForAllParallel` |
| Gets large input from users | The time doesn't explode | `Property.ForAllSizes` |

Prefer one strong rule to several weak ones. "Doesn't throw" and "has the same length" miss most bugs.

Don't calculate the expected answer with the same steps as the code, because the same mistake is then in both. If you can't find a rule that is independent of the code, write a normal test with known answers.

### Order and timing

If a bug depends on what happens first, such as a click before a redraw, make the order an input. Don't use delays or a busy machine.

- Steps without `await`: an `IStateMachine` with a command for each thing that can happen. "Sent" and "arrived" are two commands.
- `async` code: the stand-in waits where the real thing takes time, and the test generates who goes on next. Copy the helper from
  <https://ommundsen.dev/Conjecture/articles/how-to/find-timing-bugs.html>.
  Pass `configureAwaitFalse: true` when the code uses `ConfigureAwait(false)` or `HttpClient`.
- Threads that share data: `Property.ForAllParallel`.

Keep as much of the real code as you can, and replace only what takes time. Code that opens its own connection needs to get it from outside, such as an `HttpMessageHandler`. Messages on one connection keep their order, so give each direction a queue with one `Point` for its next message. Otherwise the test finds bugs that can't happen.

The stand-in must treat something that comes late as the real thing does. Check that in its code or documentation.

## 3. Write it

```csharp
using Conjecture;
using Xunit;

public record Line(string Product, int Quantity, decimal Price);

// Every Line in this test project comes from here
[DefaultStrategy]
public class Lines : IStrategyProvider<Line>
{
    public Strategy<Line> Create() => Strategy.For<Line>(line => line
        .Override(x => x.Quantity, Strategy.Integers(1, 100))
        .Override(x => x.Price, Strategy.Decimals(0.01m, 999m, scale: 2)));
}

public class CartTests
{
    [PropertyTest]
    [Example("", 0)]
    public void Padding_KeepsTheText(string text, [StrategyRange(0, 50)] int extra)
    {
        Assert.Equal(text, text.PadLeft(text.Length + extra)[extra..]);
    }

    [PropertyTest]
    public void Total_DoesNotDependOnTheOrder([FromMethod(nameof(Carts))] List<Line> cart)
    {
        Property.Label("same product twice", cart.DistinctBy(x => x.Product).Count() < cart.Count);
        Assert.Equal(Total(cart), Total([.. cart.AsEnumerable().Reverse()]));
    }

    // Few products, so that the same one comes up twice
    private static Strategy<List<Line>> Carts() =>
        from products in Strategy.Lists(Strategy.Strings(minLength: 1, maxLength: 10), minSize: 1, maxSize: 3)
        from cart in Strategy.Lists(
            from line in Strategy.For<Line>()
            from product in Strategy.ElementOf(products)
            select line with { Product = product }, maxSize: 8)
        select cart;

    private static decimal Total(List<Line> cart) => cart.Sum(x => x.Quantity * x.Price);
}
```

Strategies for other needs:

```csharp
// One of fixed values
var unit = Strategy.ElementOf(["kg", "g", "lb"]);

// Mostly one kind, sometimes a special value
var amount = Strategy.OneOf((9, Strategy.Integers(1, 1000)), (1, Strategy.Constant(0)));

// Nested input
var trees = Strategy.Recursive<Tree?>(
    Strategy.Constant<Tree?>(null),
    self => Strategy.OneOf(
        Strategy.Constant<Tree?>(null),
        from value in Strategy.Integers(-100, 100)
        from left in self
        from right in self
        select (Tree?)new Tree(value, left, right)));

record Tree(int Value, Tree? Left, Tree? Right);
```

A test parameter takes a strategy from a method with `[FromMethod]`, as `Carts` above.

For a tree built in `Strategy.Compose` by a method that calls itself, let that method make its value with `ctx.Generate`, and use `inner` inside it: `Make(IGenerationContext ctx, int depth) => ctx.Generate(inner => ...Make(inner, depth - 1)...)`. Then a failure can shrink to a part of the tree. Draw the choice to go deeper before you check the depth: `inner.Generate(Strategy.Booleans()) && depth > 0`.

- Records, classes, collections and .NET types work as parameters without a strategy. Production types need no attribute and no reference to Conjecture.
- Build values that fit instead of filtering. `Where` and `Property.Assume` are for rare exceptions.
- Build the interesting case on purpose: an item that is in the list, text with the characters that the parser knows, two equal keys.
- Don't limit the input to what you expect. Empty, negative, huge and non-ASCII values are where the bugs are, if the code allows them.
- The test class and method must be public. With MSTest the method returns `void` or `Task`, and with xUnit and NUnit it can also return `bool`.
- `await` every `Property.ForAll...`. Without it, the test passes whatever happens.
- Conjecture does the random choices. `new Random()`, `Guid.NewGuid()` or the current time in a test can't be repeated.
- The constructor and the set-up of the test class run for each example. Don't share changing state between examples.
- A property runs 100 times, so one that takes 50 ms takes 5 seconds. If the code is slow, test the part that decides without the database, files or network around it, and use small input. Lower `MaxExamples` only after that.
- Check facts that you know by heart, such as a list of primes, before you rely on them.

## 4. See what was tested

A property can pass because nothing interesting came up. Show the output of passing tests, with `dotnet test --output Detailed`, or `dotnet test --logger "console;verbosity=detailed"` if the project uses VSTest:

```text
Tested 100 examples.
  cart: empty 12%, 1 item 11%, 2 to 5 items 49%, more 28%
  same product twice: 67%
```

If a label is rare or many examples were rejected, change the strategy. `Property.Label(text, condition, atLeast: 0.1)` keeps it that way, and `atMost: 0.02` fails the test when something that may happen now and then gets common.

Then break the code on purpose, run the test and see it fail. Put the code back. To do that thoroughly, use the skill `conjecture-plant-mistakes`. If you will, write its list of mistakes before you write the properties, so that they don't steer it.

## 5. When a property fails

The message shows the smallest input that fails. Work out by hand what the right answer is for it, from the docs and the callers. Then one of these is true:

- **The code is wrong.** Show the input and both answers to the user. Fix the code only if that was part of the task, and keep the input as an `[Example]`.
- **The rule is wrong.** Correct the rule, and say what you learned.
- **The input can't happen.** Change the strategy, and name the check that prevents it. If nothing prevents it, the code is wrong.

If you may not fix a bug, say which inputs have it at the start of the property. The test then still finds other bugs:

```csharp
public class InvoiceTests
{
    [PropertyTest]
    public void Text_CanBeReadBack(string text)
    {
        Property.KnownBug("Line breaks get lost", text.Contains('\r'));
        Assert.Equal(text, Read(Write(text)));
    }

    private static string Write(string text) => text.Replace("\r", "");

    private static string Read(string text) => text;
}
```

Be exact, because every failure of these inputs is skipped. An `[Example]` with the bug still fails, so leave it out until the bug is fixed. The output of the passing test says when the bug may be fixed.

Never limit the input, catch the exception or loosen the rule only to get a green test.

A failing property saves its input next to the test, in a file such as `CartTests.Total_DoesNotDependOnTheOrder.conjecture.txt`, and tries it first in the next run. The file disappears when the property passes. Don't commit one that a wrong rule or a planted mistake left behind, and don't delete files that were there before.

## 6. Report

Say which rules you tested, which bugs you found with their smallest input, and what you left out and why.

More: <https://ommundsen.dev/Conjecture/>
