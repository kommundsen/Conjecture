# 0089. Return counterexamples as values

**Date:** 2026-12-31
**Status:** Accepted

## Context

A theorem prover uses Conjecture to look for counterexamples while it runs, not only in tests. `Property.ForAll` gives the counterexample as text, so the prover threw an exception of its own to carry the value. It also searches on several threads and wants the smallest counterexample so far. Cancelling `Property.ForAll` throws an `OperationCanceledException`, also when it had already found one.

## Decision

`Property.FindCounterexample` takes the same strategies and assertions as `Property.ForAll`, and returns a `Counterexample<T>` or `null`.

- **A new method,** because `Property.ForAll` can't return something else without breaking code that uses 1.0.
- **`onFound` gets the first counterexample and each smaller one.** It is an `Action` and not an `IProgress<T>`, because `Progress<T>` can call its handler out of order, and then the last one isn't the smallest.
- **A cancellation returns the smallest one so far.** Without one it throws, so that `null` always means that the search went on until its end or its time limit.
- **A failure that ends after the cancellation doesn't count.** Code can show a cancellation in any way, also by returning `false`. A false counterexample is worse than one that is missed.
- **The value is made again from the example.** The assertion can have changed the one it got.
- **`Exception` is `null` when the assertion returned `false`.** `Property.ForAll` throws an `InvalidOperationException` for that, which is also what a mistake in the assertion throws, such as `First()` on an empty list. Code that uses the result must be able to tell them apart.
- **One bug, and no remarks about it.** Looking for more takes time that the caller has no use for.
- **When the strategy throws, the call throws a `PropertyFailedException`,** because there is no value to return.

## Consequences

- `Property.ForAll` still throws an `OperationCanceledException` when it is cancelled, whatever it had found. Changing that could turn a cancelled test into a failed one.
- An assertion that cancels its own search and then fails loses that counterexample. `onFound` is the place to cancel.
- Shrinking still stops after a minute.

## Alternatives Considered

- **The value as an `object` on `PropertyFailedException`.** The caller has to cast it, and it doesn't fit tests with several parameters, state machines or several failures. It gives nothing while the search runs.
- **An overload of `Property.ForAll` with a callback.** The result would still be an exception.
- **An `IAsyncEnumerable` of smaller and smaller counterexamples.** It doesn't say how the search ended, and leaving the loop would have to stop an example that runs.
