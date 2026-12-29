# 0078. Fail each call in turn

**Date:** 2026-12-28
**Status:** Accepted

## Context

Code that cleans up after an exception or a cancellation is hard to test, because the clean-up only runs when something fails, and it can fail at any call. Normal properties never get there.

## Decision

Add `Property.ForAllFaults` to Core. The test wraps its fakes and says what must be true afterwards.

- **Every call, not a random one.** The test runs without a fault, then with a fault at call 1, call 2 and so on, until a run gets no fault. SQLite tests itself like this. In a prototype, one random place for each of 100 examples found a bug in a job of 40 calls in 35% of the runs, and every place found it in all of them. Above 100 calls, the steps get larger.
- **Only calls inside `Faults.Run` fail.** The test makes its objects before it and checks them after it, and a fault there would blame correct code.
- **A test without a call that can fail doesn't pass.** One example can be fine without one, such as an empty list, so this looks at all examples of a property.
- **No randomness, so no settings.** `FaultOptions` has what can go wrong, and can get more later. Generated values come from the `[PropertyTest]` or `Property.ForAll` around it, which also shrinks them. The first call that fails is reported.
- **Cancel before a call, and right after it.** Cancelling only before a call missed a semaphore that was released without being taken.
- **A leak counts only if the run without a fault has none.** Otherwise a pool of connections would be reported.
- **`Dispose` and `Close` don't fail,** and there is one fault in each run. Correct code can rarely handle more.
- **Lost answers are opt-in** (`FaultKinds.LostAnswers`). They failed 5 of 18 correct examples in the prototype. Calls that keep failing after the first one failed 3 of 18, and found nothing new, so they are left out. They can be a new value later.
- **Runs with a fault use another thread and have a time limit,** because a lock that is never released would block the test forever.
- **`DispatchProxy` implements the interfaces.** It needs code that is made at run time, so `Faults.Wrap` has the warnings for trimming and AOT. The rest of Core stays trimmable, and `Faults.Point` works everywhere.
- **A failure of `faults.Run` that the test doesn't see fails the test.** Without an `await`, a test passed although the code always throws, and CON112 can't see every form of it. The cost: a test that expects an exception without a fault has to catch it inside of `faults.Run`.

## Consequences

- Only interfaces and `Stream` can be wrapped. A class such as `HttpClient` or `DbConnection` needs `faults.Point` in a fake, a handler or an interceptor. The same goes for a delegate, and for an interface that `DispatchProxy` can't implement: one with a `ref struct`, a returned reference or an `init` property. `Faults.Wrap` refuses those with a clear message. An implementation of our own could cover them later, without a breaking change.
- An example costs one run for each call and kind of fault.
- The user must know what should be true after a failure. Only leaks, hanging and three types of exceptions are found without that.

## Alternatives Considered

- **A strategy that picks the failing call.** It needs nothing new in Core, but misses rare places, and each user has to write the fakes.
- **Changing the compiled code, or a profiler, to throw anywhere.** It would cover classes too, but it reports places that can't fail, and is a project of its own.
- **An exception type of Conjecture's own by default.** Code that catches `IOException` would never be tested.
