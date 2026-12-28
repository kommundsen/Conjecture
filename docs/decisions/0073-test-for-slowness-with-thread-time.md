# 0073. Test for slowness with the time of the thread

**Date:** 2026-12-27
**Status:** Accepted

## Context

Code with a loop inside a loop passes every test with small inputs. A test that measures time finds it, but fails for good code when the machine is busy. Hypothesis, QuickCheck and FsCheck have nothing for this.

A prototype compared the lowest of five times on the clock for a size and for an eighth of it. With 16 busy threads on 4 cores, 36 of 180 checks of harmless methods (sorting, sets, JSON) failed: a long run gets interrupted, and a short one doesn't.

## Decision

- **`Property.ForAllSizes(items, run, limit)`** takes a strategy for one item. Conjecture makes the arrays, so it can search for the slow ones: random, sorted, reversed and equal items, and small slow inputs with a part repeated.
- **`Growth` is an enum,** `Linear` or `Quadratic`. The limits behind it (powers of 1.5 and 2.5) can change without changing the API.
- **Measure the time that the processor works for the thread:** `clock_gettime` on Linux and macOS, `QueryThreadCycleTime` on Windows, and the clock elsewhere.
- **Compare a large input with up to 64 small ones that have as many items together.** Both take about equally long when the time is linear.
- **Rather miss a slow method than fail a good one.** The lowest time of the large input counts, against the middle time of the small ones. Above the limit, it is measured up to 12 times, and one time below is enough to pass.
- **Try larger inputs when the result is close to the limit.** Work that is done once for each item hides a slow part in small inputs. Between 0.3 below the limit and the limit, the size doubles until it is clear, or until one run takes 125 ms. (Added after 0.39.0, which found such a method in 1 of 12 tries. Now it is 12 of 12.)
- **Only the last five rounds of the small inputs count,** and the rounds go on while they get faster, because .NET optimizes code while it runs.
- **An input four times as large confirms a result when each item took less than 2 µs.** Items that are spread out in memory took about 15 times longer in a large input, because it doesn't fit in the cache of the processor. That stops at some size, and a slow method goes on. The power from the one to the other must be 0.3 above the limit. (Added after 0.39.1.)
- **An input 16 times as large confirms it once more.** The input four times as large can be the first one that outgrows the cache. The time for each item then also jumps, and collecting garbage adds to it. The power of the next step was at most 1.7 in 100 runs. This step is left out when an item already takes more than 2 µs, when a run or making the input takes more than 250 ms, or when the stack could fill up. (Added after 0.42.0.)
- **Two overloads for trees and other inputs.** `ForAllSizes(items, create, run)` makes the input from the arrays, so the search for slow ones works for it too: sorted numbers give a deep search tree. `ForAllSizes(create, run)` gets a size, for when the test knows which shape is slow. It takes no seed, because nothing in it is random. The time of `create` doesn't count, but above 20 ms the size stops growing. (Added after 0.39.1.)
- **The method runs on a thread with a stack of 512 MB.** A method that calls itself for each level of a deep tree would overflow a normal one, and that ends the test run. (Added after 0.39.1.)
- **The size stops growing at 96 MB of that stack.** With 8 KB for each call, 65,536 items filled all of it, and the test run ended. The first inputs show how much of the stack an item takes, and that gives the largest size. A method that never stops calling itself still ends the test run. (Added after 0.41.0.)
- **`GrowthOptions` has the options, not `ConjectureSettings`.** Most of those settings did nothing here, and each new option would have needed another overload. (Changed after 0.41.0.)
- **It also fails when the stack fills up with each item.** A stack overflow ends the process, so no test can report it afterwards. Every kind of input that was tried runs once more, on a new thread, and the system tells which pages of its stack were used (`mincore` on Linux and macOS, `VirtualQuery` on Windows). 8 bytes for each item, up to 65,536 items, is too much: code that calls itself took 24 to 160, and other code less than 2. `AllowDeepCalls` turns it off, for trees that are never deep. It is on by default, because nobody turns on a check for a crash that they don't expect. (Added after 0.40.0.)
- **Code that stops in time passes.** The method runs again with a stack that is large enough, but leaves less than the 128 KB that `EnsureSufficientExecutionStack` wants. If it then throws or goes on in another thread, it is safe. An `InsufficientExecutionStackException` counts even when the method or the test catches it: handling it can use the rest of the stack, so the depth alone doesn't show that the method stopped. That one exception excuses everything in the test. Telling which method threw would need a run in which the other one may overflow the stack, and that ends the process.
- **A quick look at up to 400 long inputs chooses which ones to measure.** Each repeats a common item, a few random ones, or a part of a string in the code under test. Three with the fastest growth are measured. The time itself says little: some items cost much work and still take equally long each. (Added after 0.39.1, which looked at inputs of 12 items. It found slow regular expressions in 23 to 58 of 100 runs, and now it's at least 95.)
- **Exponential time is found on the way up:** two steps in a row above a power of 5, measured twice. At the last size, the three sizes together are enough, because the speed of a busy machine changes and one step can look flat. Then the size goes up until the time is 32 times as long, or the size has doubled. When a run takes more than 125 ms before that, 8 times as long is enough. (Added after 0.40.0, because small inputs of random items differ: a few that cost much work looked like exponential time. With items like that, 4 of 88 tests of harmless methods failed, and now none does.)
- **An input must also take longer than its own pieces together.** Before a failure, one input is cut into 2 to 64 pieces, which run too. When a few items cost about 1,000 times as much as the others, a small input often has none of them, so a linear method looked exponential or cubic for the next one. The pieces have the same items, and 1.5 times their time is enough: a stricter limit missed slow methods for sorted items, where equal ones stay together in a piece. An input that the user makes from a size can't be cut. (Added after 0.43.0. With items like that, 9 of 29 tests of a linear method failed before, and none of 39 now.)
- **A `[PropertyTest]` without parameters stops repeating it after 30 seconds.** Each example is a full search of 2 to 12 seconds with another seed, so 100 of them took many minutes. A few still find more than one does. Examples with drawn values all run, because each one tests something else. A failure without drawn values isn't run again, because there is nothing to shrink. (Added after 0.40.0.)

- **A call that takes longer than 30 seconds fails the test.** .NET can't stop it, so nobody waits for it any more, and its thread goes on until the process ends. The steps keep a call that ends below about 4 seconds, unless its time is exponential. The limit counts 30 looks at the running call, one each second, so a computer that sleeps or is too busy to look doesn't fail a test. It isn't an option, because no useful test needs another one. (Added after 0.42.0, because a method that never returned blocked the test run without a message.)
- **Then it looks for a part of the input that is enough,** with a limit of 3 seconds. Each call that doesn't end keeps a processor busy, so it can't shrink as usual. It tries longer and longer parts from the start and stops at the first one that hangs, and then does the same from the end of that part. That costs two more such calls. First it repeats a call that ended: if that hangs too, the first one probably holds a lock, and no part says anything.
- **A `[PropertyTest]` doesn't shrink this failure,** because each try would leave another call behind.

## Consequences

- While 8 or 15 other threads kept 4 cores busy, 0 of 61 tests of harmless methods failed (17 of them with the final settings), each with about 10 kinds of input. Every quadratic method was found. This was on Linux.
- After the change for larger inputs, 0 of 189 tests of harmless methods failed: 44 on an idle machine, 129 while the full test suite ran, and 16 with 8 other busy threads.
- With trees and graphs, 0 of 376 tests of harmless methods failed, 104 of them with 8 other busy threads. Before the larger input confirmed a result, 3 of 192 did, all of them with one kind of tree. When the method was fast, the power up to that larger input was at most 1.7, and when it was slow, about 2.
- That 1.7 was not the most: one such test failed in CI with 1.86. With a smaller budget for the garbage collector (`DOTNET_GCgen0size=0x1000000`), 6 of 210 runs failed the same way, and none of 210 after the second confirming step. Eight quadratic methods were found as often as before.
- A test takes 0.4 to 7 seconds, and up to 11 with those 8 threads. After 10 seconds, no more kinds of input are tried.
- Linear and n log n can't be told apart.
- Waiting and other threads don't count, so asynchronous code can't be tested. An async lambda is refused.
- .NET can't stop a method that never ends, so up to three calls go on after the failure, and can slow down other tests. The steps are chosen so that a run should take at most about eight times as long as the one before.
- A regex that explodes needs the right characters. For `^(a+)+$` in the code under test, the characters of its pattern raise the chance from about 4 to 8 of 8 seeds.

## Alternatives Considered

- **Count allocated bytes or comparisons.** Exact, but most quadratic code does neither.
- **Only let the test make an input of a given size,** as `size => MakeTree(size)`. It fits every type, but the test must already know which input is slow. So it is only one of the overloads.
- **A number for the limit,** such as `maxPower: 1.5`. It becomes part of the compiled test, and nobody can guess a good one.
