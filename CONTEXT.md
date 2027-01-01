# Conjecture — Domain Glossary

Claude-only artifact. Strict, opinionated dictionary of Conjecture's domain terms.
Use these terms verbatim in issues, ADRs, PR text, code, comments, and conversation.
This file overrides Hypothesis-Python vocabulary, and any informal synonyms used elsewhere.

## Rules

- **Be opinionated.** When multiple words exist for the same concept, pick the canonical one and list the rest under `_Avoid:_`.
- **Flag conflicts explicitly.** When a term is genuinely ambiguous, record it under "Flagged ambiguities" with a resolution.
- **Keep definitions tight.** One sentence. Define what it IS, not what it does.
- **Show relationships and cardinality** where it isn't obvious from the definition.
- **Only project-specific terms.** General programming concepts (timeouts, retries, error types) don't belong even if used heavily. Test: is this a concept I'd have to learn to read this codebase?
- **Group by conceptual area** (Generation, Execution, Search, IR & Shrinking, Persistence, Adapters, Internals).

## Glossary

### Generation

- **Strategy** — value-producing abstraction. `Strategy<T>` is the generic type; the non-generic `Strategy` static class exposes built-in factories (`Strategy.Integers`, `Strategy.Strings`, …). _Avoid:_ generator, generate, arbitrary, producer, gen, arb, factory.
- **IGenerationContext** — imperative draw API used inside `Compose` (`Generate<T>()`, `Assume()`, `Maximize()`, `Minimize()`). _Avoid:_ IGeneratorContext, context, ctx, source, sink.
- **Compose** — strategy built by drawing from other strategies imperatively via `IGenerationContext`. _Avoid:_ build, combine, monad, bind.
  _Note (`*Builder` rule):_ A `*Builder` type is permitted **only** when it accumulates state across chained calls and produces the strategy via a terminal `Build()`. Single-op DTO factories that return `Strategy<T>` directly do **not** use the `*Builder` suffix.
- **IStrategyProvider\<T\>** — class that makes the strategy for a type. Written by the source generator, or by hand. _Avoid:_ factory, registration, adapter.
- **`[GenerateStrategy]`** — attribute marking a type for `IStrategyProvider` generation. For types in a test project and to explore, not for production code. _Avoid:_ `[Arbitrary]`, `[Generate]`, `[Strategy]`, `[Gen]`.
- **Plain type** — type without Conjecture attributes, such as a record in production code. The generator in the test project writes its strategy. In the docs: "your own type". _Avoid:_ POCO, DTO, undecorated type.
- **Default strategy** — the strategy of a provider with `[DefaultStrategy]`, used wherever a test needs that type. _Avoid:_ registration, global strategy, convention.

- **Linked data** — generated items that refer to other generated items, such as orders of a customer. _Avoid:_ graph, entity graph, relational data.
- **Parent** — item that a linked item belongs to, in `Strategy.ListsLinkedTo`. _Avoid:_ target, owner, principal.

- **Call chain** — random calls that are each made on what the one before returned, from `Strategy.CallChains`. It is a value and runs when the test says so, unlike the **Commands** of a state machine. _Avoid:_ pipeline, query, call sequence, fluent chain.

- **Damaged file** — valid file with a few changes that break readers, from `Strategy.DamagedFiles`. _Avoid:_ corrupted, mutated, fuzzed, malformed file.
- **Change** — one edit that a **Damaged file** has, such as a removed part. _Avoid:_ mutation, corruption, fault, edit.

- **Almost valid value** — valid value with one part changed, to test code that decides what is allowed. Written by hand in the test; files have **Damaged file**. _Avoid:_ mutant, mutated, near-miss, invalid value.

### Execution

- **Property** — a test method decorated with the framework-specific `[PropertyTest]` attribute. _Avoid:_ invariant, predicate, spec, theorem, law.
- **Example** — one complete run of a property with one drawn input and a resulting status. _Avoid:_ test case, trial, sample, iteration, attempt, run.
  _Note:_ "example" means a *completed* run. The unrun input is "the drawn value" or "the input", never an example.
- **Command** — one drawn operation on a system under test, in a state machine or in `Property.ForAllParallel`. _Avoid:_ action, operation, step, event.
- **Answer** — what a command returned or threw in `Property.ForAllParallel`, or an **Implementation** in `Property.ForAllEqual`. _Avoid:_ response, output, result.
- **Implementation** — one of the two functions that `Property.ForAllEqual` compares: `expected`, which is right, and `actual`. _Avoid:_ oracle, reference, candidate, version.
- **Interface rule** — something that must be true for every type with a .NET interface, such as equal hash codes for equal values, in `Property.ForAllInterfaceRules`. _Avoid:_ law, contract, axiom.
- **Lane** — the commands that one of the two threads runs, in their order. _Avoid:_ track, worker, fiber.
- **Race condition** — commands ran in parallel, and no one-at-a-time order of them gives the same answers. _Avoid:_ linearizability violation, data race.
- **Fault** — one call that throws, or a cancellation right before or after one, that `Property.ForAllFaults` puts into a run. _Avoid:_ chaos, injection, error, mutation.
- **Growth** — how the time of a method rises with the size of its input: `Linear` | `Quadratic`, in `Property.ForAllSizes`. _Avoid:_ complexity, big O, scaling.
- **Status** — outcome of a single example: `Valid` | `Invalid` | `Interesting` | `Overrun`. _Avoid:_ result, outcome, verdict.
- **Interesting** — Status meaning the property failed (the example is a counterexample candidate). _Avoid:_ failed, failing, bad, broken.
- **Invalid** — Status meaning an `Assume` rejected the example. _Avoid:_ rejected, filtered, skipped, discarded.
- **Overrun** — Status meaning the IR ran out during replay (mismatch between recorded and replayed draws). _Avoid:_ underflow, exhausted, truncated.
- **Code constant** — value that the code under test compares with, tried as an input. Comes from the compiled code that a **Property** can reach. _Avoid:_ magic number, literal, dictionary.
- **Assume** — assumption filter inside a property (`Property.Assume`); a false assumption marks the example `Invalid`. _Avoid:_ precondition, guard, require, where.
- **Label** — name for a kind of **Example** that a property counts (`Property.Label`), optionally with the lowest share that is enough and the highest that is allowed. _Avoid:_ tag, category, classification, coverage, cover.
  _Note:_ `Maximize` and `Minimize` also take a `label`, which names an **Observation**.
- **Known bug** — bug that a property skips (`Property.KnownBug`); an example that fails with it is `Invalid`. _Avoid:_ expected failure, suppression, ignore, skip list.
- **Tally** — count of the kinds of arguments and the labels of the examples in one test. _Avoid:_ statistics, distribution, histogram.
- **Different failures** — failures of one run whose exceptions have another type or come from another place in the user's code. The same call twice in one statement is one place. One bug can cause several. _Avoid:_ distinct bugs, failure groups, buckets.
- **Phase** — pipeline stage: `Generation` | `Targeting` | `Shrinking` | `Replay`. _Avoid:_ stage, step, mode.

### Search & Targeting

- **Target** — directs search using a numeric **observation** (`Maximize` / `Minimize`). _Avoid:_ optimize, score, fitness.
- **Observation** — labelled `double` recorded by `Maximize` or `Minimize` on `Property` or `IGenerationContext` during an example. _Avoid:_ metric, signal, sample, measurement.
- **Targeting** — phase that hill-climbs observations across labels round-robin. _Avoid:_ optimization, search, tuning.

### IR & Shrinking

- **IR** — intermediate representation; the recorded sequence of choices made during one example. _Avoid:_ buffer, choice sequence, draw log, trace, history.
- **IRNode** — atomic IR entry (`Integer`, `Boolean`, `Bytes`, `Float32`, `Float64`, `StringLength`, `StringChar`, `CommandStart`). _Avoid:_ choice, draw, decision, op, instruction.
- **Shrink** — reduce a failing IR to a simpler counterexample that still fails. _Avoid:_ minimize, reduce, simplify, narrow, contract.
- **Counterexample** — value that a property is false for; `Property.FindCounterexample` returns it as a `Counterexample<T>`. _Avoid:_ failing input, witness.
- **Remark** — text after an argument of the smallest counterexample that says which other values fail. _Avoid:_ hint, comment, note.
- **Shrink pass** — one reduction strategy applied during shrinking (e.g. `ZeroBlocksPass`, `DeleteBlocksPass`, `LexMinimizePass`). _Avoid:_ rule, transform, step, reducer.
  _Note:_ pass class names use `Minimize`/`Reduce` for historical reasons; conversation and public terminology stays **shrink**.

### Persistence

- **Example Database** — the smallest failing IR of each different failure of a test, in a `.conjecture.txt` file next to its source file; replayed on next run, and deleted when the test passes. _Avoid:_ cache, store, repository, db, recorder.
- **Unfinished example** — example that was running when its test process ended; its input is in `.conjecture/running/` in the output folder, and the next run tries it first. _Avoid:_ crash dump, journal, checkpoint.
- **Reproduction** — exported standalone failing example (`.conjecture/repros/`). _Avoid:_ repro, reproducer, replay file, regression case, snapshot.

### Adapters

- **`[PropertyTest]`** — per-framework test attribute (Xunit.V3, NUnit, MSTest). All take the same settings. _Avoid:_ `[Property]`, `[Conjecture]`, `[Test]`, `[Theory]`, `[Fact]`.
- **`[Example]`** — attribute supplying pre-canned inputs that become Examples when run (e.g. `[Example(1, 2, 3)]`). _Avoid:_ `[Sample]`, `[InlineData]`, `[TestCase]`.
- **`[ExamplesFromMethod]`** — attribute naming a static method that returns such inputs, for types that an attribute can't hold. _Avoid:_ `[MemberData]`, `[TestCaseSource]`, `[DynamicData]`, `[ExamplesFrom]`.

### Internals

Names that are `internal` to `Conjecture.Core`. Use only when discussing implementation; do not surface in public docs.

- **ConjectureData** — per-example runtime state: PRNG, recorded IR, observations, status. _Avoid:_ context, state, run, recorder.
- **ShrinkState** — shrinker's per-attempt working state (current IR + shrink count). _Avoid:_ context, state.
- **Experiment** — replay of the smallest counterexample with some arguments changed, to find its **Remarks**. _Avoid:_ trial, probe.
- **TestRunner** — orchestrator that drives Phases over a Property. _Avoid:_ engine, executor, driver.
- **Round** — normal run of a test with one seed (`TestRound`). A test with a `Duration` has as many as fit. _Avoid:_ pass, iteration, batch.

## Relationships

- A **Property** runs many **Examples**.
- An **Example** has exactly one **Status** and exactly one recorded **IR**.
- An **IR** is an ordered list of **IRNodes**.
- An `Interesting` **Example** triggers **Shrinking**, which applies many **Shrink passes** to the **IR**.
- A successfully shrunk `Interesting` **Example** is persisted to the **Example Database** and may be exported as a **Reproduction**.
- **Targeting** consumes **Observations** recorded during the **Generation** phase to bias subsequent draws.
- A **Plain type** that a test uses, or a `[GenerateStrategy]`-annotated type, produces an **IStrategyProvider\<T\>** at compile time, which yields a **Strategy\<T\>** at runtime.

## Layering convention

`Conjecture.Core` holds the engine and everything a property needs. The other packages each add a test framework: `Conjecture.Xunit.V3`, `Conjecture.NUnit` and `Conjecture.MSTest`. All public types are in the namespace `Conjecture`, whichever package they come from, so one `using` shows everything. The exceptions are `Conjecture.Interactive` and `Conjecture.Generated`, which only generated code uses. Internal code is in `Conjecture.Internal`.

## Naming the public API

1. **One entry point per task.** `Strategy.` makes values, `Property.` holds what you call inside a test, and `[PropertyTest]` marks the test.
2. **Factories are the .NET type name in plural:** `Guids()`, `TimeZones()`, `DateOnlys()`.
3. **Text in a format ends in `Strings`,** and identifiers end in `Ids`: `EmailAddressStrings()`, `IanaTimeZoneIds()`.
4. **Changes to a strategy are methods, never properties.** `Near…` moves values toward an edge case, and `With…` adds or changes something.
5. **Use .NET's spelling, and no abbreviations:** `IPv4` and not `Ipv4` or `V4`, `cancellationToken` and not `ct`, `Options` and not `GenOptions`.
6. **Limits come in pairs, minimum first:** `minSize, maxSize` for collections, `minLength, maxLength` for text, `min, max` for values.
7. **A method that starts from a strategy calls it `source`.**

`PublicApiNamingTests` checks rules 4 to 7.

## Room to grow after 1.0

These keep later versions free of breaking changes. `PublicApiGrowthTests` checks rules 1 and 2.

1. **Types that Conjecture creates have no public constructor,** no `Deconstruct` and no public setters: `StateMachineRun`, `ExecutedStep`. Then they can get more properties.
2. **Settings of attributes use `set`,** never `init`, and never a constructor parameter.
3. **No parameters that exclude each other.** Make an overload for each, so none is silently ignored: `Strings(minLength, …)` and `Strings(alphabet, …)`.
4. **Return the type that a strategy makes,** such as `HashSet<T>`, and not an interface of it. It fits everywhere, and `Strategy<T>` isn't covariant.
5. **An interface that users implement gets a new member only with a default implementation.**
6. **Wrong arguments throw at once:** `ArgumentNullException`, `ArgumentOutOfRangeException` for limits, and `ArgumentException` for the rest.

## Flagged ambiguities

- **"Conjecture"** — both the project name and the engine name. Disambiguate as _the project_, _the engine_, or _the IR_. Never use bare "Conjecture" to mean the algorithm.
- **"reduce" vs "shrink"** — shrink-pass class names use `Minimize`/`Reduce`; the verb in conversation, comments, public API, issues, and PRs is **shrink**.
- **"example"** — refers to a *complete* run with a Status, not the raw drawn value. Use "drawn value" or "input" for the pre-execution value. The `[Example(args)]` attribute supplies the inputs of examples, which become Examples when run.
- **"provider"** — means `IStrategyProvider<T>` (source-gen artifact). It is *not* the Hypothesis-Python "provider" concept (alternative backend for the IR engine). If the latter ever lands, rename one of them first.
- **"generator"** — banned in prose, code, and public API. The C# port standardised on **Strategy** for both the generic type (`Strategy<T>`) and the factory (`Strategy.Integers()` etc.). The only remaining use of "generator" in the repo is the `Conjecture.Generators` source-generator project — that is now unambiguous since the `Generate` static class no longer exists.

## Example dialogue

> **Maintainer:** "The fuzzer found an `Interesting` Example on seed 0x4A2 — Phases ran Generation then Shrinking, but Shrinking stalled after three passes."
> **Claude:** "I see — the IR has a `CommandStart` IRNode the lex-minimize pass can't reorder past. Want me to add a Shrink pass that handles command boundaries, or persist the unshrunk Example to the Example Database and export a Reproduction so we can iterate offline?"
> **Maintainer:** "Persist and export. And remind me — is the failing input itself an Example?"
> **Claude:** "No. The Example is the run; the failing input is the drawn value extracted from the Example's IR. The Reproduction file embeds the IR, not the value."
