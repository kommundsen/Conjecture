# 0075. Compare two implementations

**Date:** 2026-12-28
**Status:** Accepted

## Context

After refactoring, the old code says what the new code should do. With `Property.ForAll`, a test for that has to handle exceptions itself, and it easily goes wrong: the first implementation changes the input that the second one gets, or a record with a list is never equal to another one.

## Decision

Add `Property.ForAllEqual(strategy, expected, actual)` to Core, with overloads for `Task` and `ValueTask`.

- **The name says `Equal`,** not `Same`, which means the same object in xUnit and NUnit.
- **Each implementation gets its own input.** The input is made twice from the same recorded choices, so any strategy works and nothing has to be copied.
- **An exception is an answer, and only its type counts.** Refactoring often changes messages.
- **Results are compared by what is inside of them.** An `Equals` that someone wrote decides for its type. Records and structs compare all fields, as they do themselves, but with the elements of collections. Other classes compare their public properties and fields, which the message shows too. Types of .NET without an equality, such as streams, are never equal, so that a test doesn't pass without a comparison. The message then suggests a comparer.
- **If both implementations throw for every input, the run fails.** Random text for a parser would otherwise pass without comparing a result.
- **Constants come from both implementations,** because a special case that is missing in the new code is only in the old one.

## Consequences

- A strategy that gives another value from the same choices, such as one with a counter, gives false differences.
- A difference in a private field of a class without `Equals` isn't found.
- A strategy that makes valid input very rarely can fail a run by chance.
- A method that is passed by its name leads to the assembly that has it, so the assembly settings of the test project don't apply.

## Alternatives Considered

- **Only `Equals`.** Two results of a class without `Equals`, or a record with a list, would always differ.
- **Compare exception messages.** Too many false differences. The implementations can catch the exception and return its message.
- **Compare the inputs afterwards too.** It finds a new method that changes its argument, but fails for code that may do so. Returning the input does it on request.
- **An overload for a synchronous and an asynchronous function.** `Task.FromResult` is enough.
- **An overload for classes with state.** A list of calls as the input covers it.
