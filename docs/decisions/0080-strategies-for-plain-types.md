# 0080. Strategies for types without attributes

**Date:** 2026-12-28
**Status:** Accepted

## Context

A record needed `[GenerateStrategy]` and `partial` before a test could generate it. So production code had to reference a test library, and carried limits such as `[StrategyRange]` that say how to test a type, not what it is. Types from other packages couldn't be generated at all. The alternative was a provider by hand for each type.

## Decision

The source generator in the test project writes the strategies for the types that the tests use.

- **The tests name the types.** The generator starts from `[PropertyTest]` parameters and calls of `Strategy.For<T>`, and follows constructor parameters and settable properties to the types inside. The compiler knows the members of types from other projects too.
- **`[assembly: GenerateStrategy<T>]` for the rest.** Only generic code can use a type that the generator doesn't see.
- **`[DefaultStrategy]` holds the limits.** It is explicit, because an `IStrategyProvider<T>` that is found on its own would change other tests when someone adds it for one. Inside its `Create`, `Strategy.For<T>` gives the generated strategy, so it says only what is different.
- **Subtypes come from the project of the base type.** There, a new one is almost always one that the code must handle. Searching all references would change tests when a reference is added, and is slow.
- **A type that can't be generated is a build error with the reason,** at a call of `Strategy.For<T>`. For a parameter it stays the warning CON109.
- **`[GenerateStrategy]` stays,** for types in the test project and to explore. The docs lead with types without it.
- **Nullable references are sometimes `null`, and settable properties are set.** Otherwise code that handles them would never run in a test, and nobody would notice.

## Consequences

- Production code needs no reference to Conjecture.
- A type that refuses values in its constructor fails until someone limits them. The message shows the call and links to the steps.
- Each test project that uses a type gets its own copy of the generated code.
- In a trial with 300 types that refer to each other and 1,000 properties, the generator adds about 0.13 seconds after each edit, and about one second the first time.
- A type with `[GenerateStrategy]` in another project doesn't use a `[DefaultStrategy]` of the test project, because its code is already compiled.

## Alternatives Considered

- **Reflection at runtime.** It needs no generator, but fails in a test run instead of the build, and doesn't work with trimming and native AOT.
- **`[assembly: GenerateStrategy<T>]` for each type.** It is explicit, but one more line for each type that the test already names.
- **Every provider in the test project is a default.** It needs no attribute, but existing projects have several providers for the same type, and built-in types would change too.
