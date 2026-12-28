# 0079. Chains of calls from their types

**Date:** 2026-12-28
**Status:** Accepted

## Context

Bugs in LINQ providers and fluent APIs are often in combinations of calls. A state machine can generate calls, but it runs them at once and on one object, and it needs a type for the commands. To run the same query on a database and on a list, every test needed its own strategy with a function and a text for each call.

## Decision

Add `Strategy.CallChains<TStart, TResult>`. It returns a `CallChain` that runs only when the test calls `Run`.

- **Lambdas with typed parameters.** `(IQueryable<Item> q, int n) => q.Take(n)` says where the call fits, what it needs and what it returns, and the compiler checks it. A call fits after each one whose declared return type can be assigned to its first parameter.
- **The declared types decide, not the objects.** So a chain is known before anything runs, and is the same for each implementation.
- **The length is drawn first.** Then only calls are possible that still allow a chain of that length with the right end. Otherwise a few calls such as `Count` would make most chains short.
- **A call that no chain can have throws.** A wrong type would otherwise go unnoticed, because the test passes without that call.
- **The recorded choice is the index among all calls.** After shrinking removes a call, the next ones keep their meaning. One that no longer fits becomes the same call for the new type, or else an earlier one.
- **The failure shows C#.** The compiler gives the source code of the lambda (`CallerArgumentExpression`). A small reader replaces the parameters by the chain so far and the values. Where it can't, the value stands in a comment behind the call.
- **A call in a chain is no place of a failure.** Two chains that end with other calls can have the same bug.

## Consequences

- In a trial, five kinds of bugs shrank to the shortest chain in all of 60 runs each.
- The first parameter needs a type that both implementations have.
- Calls with more than two generated arguments need a tuple. More overloads can be added later.
- A call can't depend on the state. State machines are for that.

## Alternatives Considered

- **Expression trees.** They have the code as data, but no statements, optional arguments or `?.`, and the texts have generated names for captured variables.
- **Finding the methods of a type by reflection.** It needs no lambdas, but it can't know which arguments make sense, how to fill in generic methods, or which extension methods to use.
- **A method for each type, such as `calls.On<IQueryable<int>>().Add(q => q.Distinct())`.** It is no shorter for most types, and a second thing to learn.
