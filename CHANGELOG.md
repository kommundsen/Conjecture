# Changelog

All notable changes to Conjecture are documented here.

Format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Since 1.0.0, versions follow [SemVer](https://semver.org/). [Versions and compatibility](https://ommundsen.dev/Conjecture/articles/reference/versions.html) says what that covers.

---

## [Unreleased]

## [1.3.0] — 2027-01-02

### Changed

- A `Property.Label` limit that isn't a share, such as `atMost: 5` for 5%, ends the test with a `ConjectureException` about the value. In an `[Example]`, the message is the same, inside the usual `PropertyFailedException`. It showed as a failing example and was saved, as if the tested code were wrong
- The how-to page on timing bugs covers code that opens its own connection, shorter failures and running the work in rounds

### Fixed

- The `Interleaving` class on the how-to page about timing bugs failed correct code that uses `RunContinuationsAsynchronously`, such as `SemaphoreSlim`, with "Something waits for more than Point". For code with `ConfigureAwait(false)`, such as `HttpClient`, it now takes `configureAwaitFalse: true`. When code hangs, it shows the order so far. A loop that makes many of them no longer gets slower. **If you copied the class, copy it again**
- The code fix for CON121 works for an extension method called as `ctx.Make(depth - 1)`
- CON121 warns about a method in an `extension(IGenerationContext ctx)` block that calls itself, and no longer when a redraw is stored first, as in `x = Make(ctx, max); return x;`
- CON121 no longer warns when a method doesn't use what it gets from calling itself, or only calls itself to draw again
- Failing trees made with `Strategy.Compose` no longer keep levels that the failure doesn't need, such as `(((50+50)+0)+0)` instead of `(50+50)`. That happened when a method stops at its deepest level before it draws the choice to go deeper, as in `depth > 0 && ctx.Generate(Strategy.Booleans())`. The same goes for parts that a loop adds after drawing `ctx.Generate(Strategy.Booleans())`. Saved examples and seeds give the same values as before

---

## [1.2.0] — 2027-01-02

### Added

- `Property.Label` takes `atMost`, and [fails the test when too many examples have the label](https://ommundsen.dev/Conjecture/articles/how-to/see-what-was-tested.html#require-a-share). As with `atLeast`, a share that is only a bit off can be chance, so more examples run before it fails. The failure shows the simplest example with the label, and how to reproduce it. So does the warning when the share may be chance
- `context.Generate(inner => …)` in `Strategy.Compose`, short for `context.Generate(Strategy.Compose(inner => …))`. Use it for the inner values of a method that calls itself, so that failures can shrink to a part of the value
- Analyzer rule CON121, a warning with a code fix: a method passes its `IGenerationContext` on to itself, or runs again in a class that keeps it. It works, but failures stay larger. The fix is to let that method make its value with `ctx.Generate`. **A build that treats warnings as errors stops until this is done**
- [How to find timing bugs in async code](https://ommundsen.dev/Conjecture/articles/how-to/find-timing-bugs.html), such as a click that gets lost: the test generates the order, without delays. The skill `conjecture-write-properties` says when to do it

### Changed

- You can step into Conjecture's source in your debugger: turn off Just My Code, and it gets the files from GitHub. The debug symbols are now inside the assemblies, which makes `Conjecture.Core.dll` 132 KB larger. Stack traces that go through Conjecture show its file names and line numbers

---

## [1.1.1] — 2027-01-01

### Changed

- The skills for coding agents show how many tests ran for each planted mistake, so that a test filter that matches nothing no longer looks like a result. They also have a loop for PowerShell, say when to stop and how to set a deadline for mistakes that hang, and show more strategies
- The [output of a passing test](https://ommundsen.dev/Conjecture/articles/how-to/see-what-was-tested.html) shows the numbers that came up, such as `0 10%, 1 to 9 90%`. It showed `1 to 1000` also for a parameter that only goes from 0 to 9

### Fixed

- A `Property.Label` with `atLeast` no longer fails a test when the examples with the label are the ones that `Property.KnownBug` skips. They count for the share, if they get to the label before they fail

---

## [1.1.0] — 2027-01-01

### Added

- `Property.FindCounterexample` [returns the smallest counterexample as a value](https://ommundsen.dev/Conjecture/articles/how-to/get-the-counterexample-in-code.html), for code that needs more than a failing test. It can report each smaller one while it still searches, and a cancelled search returns the smallest one so far. Its `Exception` is `null` when the check returned `false`, so you can tell that from a check that crashed
- `Conjecture.Xunit.V3`, `Conjecture.NUnit` and `Conjecture.MSTest` contain [two skills for coding agents](https://ommundsen.dev/Conjecture/articles/how-to/use-a-coding-agent.html). One finds what is worth testing in your code and writes the properties. The other checks your tests with mistakes that it puts in a copy of your code. Microsoft's tool `dotnet-package-skills` copies them to your repository

### Changed

- Failures with nested values, such as expressions and trees, shrink further. Some kept levels around the smallest value that did nothing, such as `0 + --0` for a bug that only needs `--0`. This works for `Strategy.Recursive`, for methods that call themselves inside `Strategy.Compose` ([with a `Strategy.Compose` for each inner value](https://ommundsen.dev/Conjecture/articles/how-to/generate-recursive-structures.html#build-the-value-in-a-method-of-your-own)), and for your own types that contain themselves. Seeds give the same examples as in 1.0.0

### Fixed

- The tests in [How to test an MCP server for security gaps](https://ommundsen.dev/Conjecture/articles/how-to/test-mcp-server-security.html) no longer miss an error with a path when the argument is short, such as `a` or `/`. They also find paths in `/srv/` and the line of a source file, such as `Shop.cs:line 12`

---

## [1.0.0] — 2026-12-31

The first stable version. Your code keeps compiling and running with every 1.x: breaking changes only come with 2.0. [Versions and compatibility](https://ommundsen.dev/Conjecture/articles/reference/versions.html) says what an update can still change, such as the examples that a seed gives.

Most projects can update from 0.47.0 without changing any code. Update all Conjecture packages together.

### Breaking changes

- A negative `DurationSeconds`, `TimeLimitSeconds` or `DeadlineMilliseconds` on an attribute makes the test fail. It silently meant no limit, like 0. In code, a `Deadline` of 0 or less throws an `ArgumentOutOfRangeException`, as `Duration` and `TimeLimit` do
- `Conjecture.Xunit.V3`, `Conjecture.NUnit` and `Conjecture.MSTest` need exactly the same version of `Conjecture.Core`. If the test project gets another one, NuGet [warns or stops the build](https://ommundsen.dev/Conjecture/articles/how-to/troubleshoot.html#the-build-shows-nu1107-nu1605-or-nu1608). Before, every test could fail with a `MissingMethodException`
- `Conjecture.NUnit` only accepts NUnit 4 and 5, and `Conjecture.MSTest` only MSTest 4. A later major version could break them. `Conjecture.Xunit.V3` already had such a limit

### Added

- `TimeLimit`, or `TimeLimitSeconds` on the attributes, [limits the time of a whole test](https://ommundsen.dev/Conjecture/articles/reference/settings.html#limit-the-time-of-a-test), shrinking included. A test that runs out of time passes when no example failed, with [a warning](https://ommundsen.dev/Conjecture/articles/reference/settings.html#where-the-warning-shows), and otherwise shows the smallest failing example so far
- The docs say how to [delete the saved examples of renamed or removed tests](https://ommundsen.dev/Conjecture/articles/how-to/manage-example-database.html#delete-files-of-renamed-or-removed-tests)

### Changed

- The first example of a test may run for 30 seconds past its `Deadline` before the test fails, instead of 5. On a slow computer, .NET can need that long to load and compile the code. Later examples keep the 5 seconds
- When an example is too slow and its strategy took a good part of the time, the message shows the time of both the strategy and the test. It says that a strategy is slow when the test alone would have met the deadline
- `Strategy.DamagedFiles` makes damaged JSON files faster than in 0.47.0, which had become slower than 0.46.0
- [How to test an MCP server for security gaps](https://ommundsen.dev/Conjecture/articles/how-to/test-mcp-server-security.html) also finds errors that say too much in a server without users, and works for tools with an `id` that is a text. Two of its tests failed for correct servers on .NET 11, and another one when an error repeated an argument such as `A:\`, also inside an object or a list
- The log and the trace tag `conjecture.seed` write a seed like the message of a failing test: `0xABC`, not `0x0000000000000ABC`
- [How to generate recursive structures](https://ommundsen.dev/Conjecture/articles/how-to/generate-recursive-structures.html) shows how to generate code with types and variables, and how to get fewer single leaves

### Fixed

- With `MaxExamples` above 10,737,418, a test could pass without running a single example, also when it always fails
- A quick test with a `Duration` of more than about 20 minutes could run past its time, because the number of its examples got too large to count
- With a `Deadline` of more than 12 days, a correct test failed. So did one with `TimeSpan.MaxValue`
- When shrinking stops early, the message says whether that was because of the `TimeLimit` or the usual limit of one minute
- `Property.Minimize` and `Property.Maximize` hardly got closer when a number could be both negative and positive. A search for 777 among all `int` values with 400 examples typically ended 264 away, and now finds it. A seed gives other examples in tests that use them
- With `Duration` or `CONJECTURE_DURATION_SECONDS`, the message of a failing test counted only the examples of the last round. "Found after 16 examples" could mean 616
- When `Strategy.DamagedFiles` changed the same JSON value twice, the smallest example often kept a change that isn't needed. The same goes for a change of the first item in a list after the one before it was removed. A seed gives the same files as in 0.47.0
- CON310, CON311 and CON315 suggested `[InternalsVisibleTo]` for a private subclass, where it can't help. They now suggest a provider with `[DefaultStrategy]`

---

## [0.47.0] — 2026-12-30

### Added

- The docs say how C# 15 [closed hierarchies](https://ommundsen.dev/Conjecture/articles/reference/generate-for.html#closed-hierarchies) work. They need no attribute
- The warning CON315 names the subclasses of a `closed` class that the test project can't see. A test never gets values of them

### Changed

- The first example of a test gives no warning when it misses its `Deadline` and is fast enough the second time. It is often slower, because .NET compiles the code for it
- [How to test an MCP server for security gaps](https://ommundsen.dev/Conjecture/articles/how-to/test-mcp-server-security.html) also checks arguments after a `?` in an address, queries sent with POST, and errors that repeat a very long argument. Its fake service works with servers that cache answers or repeat failed calls

### Fixed

- When `Strategy.DamagedFiles` made several changes, the smallest example could keep one that isn't needed. Leaving it out moved the next change to another place in the file. A seed gives other files with several changes than before
- When an example is too slow because of its strategy, the message says how long the strategy took. It only showed the input, so you looked for the reason in your own code
- Shrinking sometimes stopped one step early, such as at 1 where 0 fails too
- CON310 and CON311 said that no type inherits from an abstract class or implements an interface, when the types are there but the test project can't see them. The message now says so

---

## [0.46.0] — 2026-12-29

### Added

- `Property.Label(text)` without a condition [counts the examples with the same text](https://ommundsen.dev/Conjecture/articles/how-to/see-what-was-tested.html#count-a-kind-of-example)
- [How to test an MCP server for security gaps](https://ommundsen.dev/Conjecture/articles/how-to/test-mcp-server-security.html) also checks the calls to other services, error messages that say too much and very long arguments. It has a version for servers without users
- [How to test damaged files](https://ommundsen.dev/Conjecture/articles/how-to/test-damaged-files.html#use-what-was-read) says to use what was read, where many bugs are
- The docs site has the whole changelog, and nuget.org shows the changes of each version

### Changed

- An example that misses its `Deadline` gets at least 5 seconds more before the test fails, where it was 1 second. A busy computer could still fail a test for no reason with a single longer pause. A loop that never ends now takes that much longer to fail with a short deadline
- `Strategy.DamagedFiles` rarely renames a JSON property to half of an emoji. It often hid other failures, because .NET throws as soon as it reads such a name
- [Versions and compatibility](https://ommundsen.dev/Conjecture/articles/reference/versions.html#what-can-change-in-any-version) says that a minor version of 1.x can add kinds of damage, faults and interface rules, which can fail a test that passed

### Fixed

- A property test could end the process with a stack overflow before its first example. It happened when the code under test has over 5,000 methods and a class doesn't override a default method of its interface. Until you update, `UseCodeConstants = false` avoids it
- When the deadline passes while a strategy still makes the input, the message says so. It showed `<InvalidOperationException>` as the input, or never came if the strategy never ends
- Shrinking stopped early when one number is the limit of others, such as the nodes of a graph and its edges, and when two loops of a strategy draw values for the same items
- The errors for `Override` show the selector as in your code, and say to leave out a cast
- The error of `Property.ForAllFaults` when `faults.Run` threw and the test passed said to await `faults.Run`, also when the test does. It now names both reasons
- Some lines of a message of `Property.ForAllInterfaceRules` weren't indented in the output of xUnit on Windows
- The messages about a deadlock in `Property.ForAllParallel`, and about an example that didn't finish in an earlier run, wrote `0,5 seconds` on a computer with a decimal comma. They now write `0.5 seconds`, like the other messages

---

## [0.45.0] — 2026-12-29

### Breaking changes

- `Property.ForAllFaults` fails when `faults.Run` threw and the test passed anyway. This finds every forgotten `await`, also the ones that CON112 can't see. A test that expects an exception without a fault must [catch it inside of `faults.Run`](https://ommundsen.dev/Conjecture/articles/how-to/test-clean-up-after-failures.html#when-the-code-should-throw)
- `Strategy.For<T>(c => c.Override(...))` throws a `ConjectureException` when a property is overridden twice, where the last one won. It also throws one, and no `ArgumentException`, when the selector isn't a property of the type

### Added

- [How to test an MCP server for security gaps](https://ommundsen.dev/Conjecture/articles/how-to/test-mcp-server-security.html)

### Changed

- `Strategy.DamagedFiles` keeps three in four damaged JSON files valid, and changes what is in them: a property is missing, comes twice or has another type, or a number is too large. About 90% of the files were only syntax errors, which the JSON reader finds. A failure shows the path, such as `$.lines[0].price removed`. [Damage a JSON file](https://ommundsen.dev/Conjecture/articles/how-to/test-damaged-files.html#damage-a-json-file)
- `Property.ForAllInterfaceRules` tries the empty text, texts with a space at the start or end, and numbers next to each other much more often. It finds a `TryParse` that throws for an empty text, or one that accepts spaces when `Parse` doesn't, in nearly every run
- `Property.ForAllSizes` writes the sizes that it tried and the seed to the output when it passes
- The errors for `Override` say how to override a property of a property, and what to do for interfaces and types such as `Uri`. The old advice led to the same error again
- An example that misses its `Deadline` is tried again, and the test fails only when it is too slow both times or never ends. A busy computer could fail a test for no reason. A loop that never ends now fails the test after twice the deadline, or one second more when the deadline is shorter than a second
- `Strategy.DamagedFiles` shows the text around each change when the valid file is text, and the summary of a passing test shows the kinds of changes. [How to test damaged files](https://ommundsen.dev/Conjecture/articles/how-to/test-damaged-files.html) says how to count the files that your code could still read
- `Property.ForAllInterfaceRules` says that no value could be made when the strategy throws, such as for a value that the constructor refuses. It read like a broken rule

### Fixed

- The input that ends the test process stayed hidden when xUnit runs with VSTest. The next run now also writes it to [`crash.txt`](https://ommundsen.dev/Conjecture/articles/how-to/find-crashes-and-hangs.html#when-xunit-runs-with-vstest) in the output folder
- Shrinking stopped early when a number or another list decides how many values are drawn, such as in a loop in `Strategy.Compose`. It now reaches the smallest example in many more cases
- A list was said to fail `unless empty` when the smallest example has an item that isn't the simplest one, such as `[[0, 0]]` when `[[0]]` passes

---

## [0.44.0] — 2026-12-29

### Breaking changes

- `Strategy.For<T>(c => c.Override(...))` throws a `ConjectureException` when an override has no effect or nothing was generated for the type. It was an `ArgumentException` or `InvalidOperationException`, which the test reported as a falsifying example with a seed
- CON112 also reports a `faults.Run` with an async function whose task goes to a discard, as in `_ = faults.Run(...)`, or to a variable that nothing reads. The test could pass although the code always throws
- `Property.ForAllSizes` can fail for more methods that call themselves, see Fixed

### Added

- When an input ends the test process, such as with a stack overflow, the next run [shows that input](https://ommundsen.dev/Conjecture/articles/how-to/find-crashes-and-hangs.html) right before it tries it again. When someone stopped a test that never ended, the next run fails with the input after 30 seconds. `SaveExamples = false` turns this off
- `Property.ForAllInterfaceRules(strategy)` checks that a type follows the rules of the .NET interfaces that it implements: `IEquatable<T>`, `IComparable<T>`, `IParsable<T>`, `ISpanFormattable`, their span and UTF-8 versions, and the operators. It finds equal values with different hash codes, a `CompareTo` that overflows, or a `TryParse` that throws. `except` leaves out a rule that a type breaks on purpose. [Check Equals, CompareTo and Parse](https://ommundsen.dev/Conjecture/articles/how-to/check-interface-rules.html)
- `Strategy.DamagedFiles` makes a few changes to a valid file, such as a wrong size or a missing part, to [test code that reads files](https://ommundsen.dev/Conjecture/articles/how-to/test-damaged-files.html). A failure shows the changes instead of the bytes
- `MemoryLimitMegabytes` in the settings and on `[PropertyTest]` fails an example that allocates more memory than that

### Changed

- `Deadline` also stops a synchronous test that never ends, and the message shows the input. The test run waited forever. With a deadline, a synchronous test now runs on another thread than the constructor of its test class
- The summary of a passing test shows at most 5 parts of each argument, such as the properties of a record, and says how many more there are. [How to see what a property tested](https://ommundsen.dev/Conjecture/articles/how-to/see-what-was-tested.html) says how to leave the summary out
- Long strings shrink much faster. One that fails from 50,000 characters took the full minute and ended in random characters. It now takes 6 seconds and ends in the same simple character

### Fixed

- `Property.ForAllSizes` missed a possible stack overflow when each call takes exactly 64, 128 or 256 KB of the stack
- `Property.ForAllSizes` found exponential time less often on a busy machine, or called it something like `n to the power of 8.8`. It now measures again before it stops at a small input, and always measures the slowest inputs that it found
- `Property.ForAllSizes` called a linear method exponential or cubic when a few items cost about 1,000 times as much as the others. A small input often had none of them. It now also compares an input with its own pieces, which have the same items
- One bug was sometimes shown as two or three different failures with the same exception and stack trace, when one statement makes the same call more than once, such as `(decimal)price + (decimal)amount`. It's now one failure

### Documentation

- [How to add Conjecture to an existing solution](https://ommundsen.dev/Conjecture/articles/how-to/add-to-existing-solution.html), also next to xUnit v2, where `dotnet test` stopped with an error about VSTest
- What to do when the build fails with CA1707 because of underscores in the names of tests
- [How to test an ASP.NET Core app for security gaps](https://ommundsen.dev/Conjecture/articles/how-to/test-aspnetcore-security.html), such as an endpoint that shows the data of another user

---

## [0.43.0] — 2026-12-28

### Breaking changes

- **Your own types no longer need `[GenerateStrategy]`,** see Added. Existing code keeps working, but take the attributes out of production code, so that it no longer depends on Conjecture. [Move the attributes out of production code](https://ommundsen.dev/Conjecture/articles/how-to/use-source-generators.html#move-the-attributes-out-of-production-code) has the details:
  1. Remove `[GenerateStrategy]`, and `partial` if nothing else needs it, from the types
  2. Remove `[StrategyRange]` and the other limits. Write them in a provider with `[DefaultStrategy]` in the test project
  3. Remove `[From<OrderStrategyProvider>]` and similar ones from the tests
  4. Remove the package `Conjecture.Core` from the production project
- CON105 is gone. It suggested `[From<OrderStrategyProvider>]` on a parameter, which changed nothing
- CON310, CON311 and CON312 are only reported for types that Conjecture can't generate, and say which part of the type is the reason. `Strategy.For<T>()` of an interface or abstract class works when a type in the same project implements it
- `Strategy.For<T>(c => c.Override(...))` throws an `ArgumentException` for a property that the strategy doesn't set, such as a calculated one. The override had no effect, and the test ran without it
- `Property.ForAllFaults` takes a `FaultOptions`, like the `GrowthOptions` of `ForAllSizes`:

  | Before | Now |
  |---|---|
  | `exception: () => new HttpRequestException()` | `new() { Exception = () => new HttpRequestException() }` |
  | `kinds: FaultKinds.LostAnswers` | `new() { Kinds = FaultKinds.LostAnswers }` |

- `FaultKinds.Default` is `Exceptions | Cancellation`, so `Default | LostAnswers` tries all three. It was 0, and only the lost answers were tried. `default(FaultKinds)` is no longer allowed
- Calls fail only inside of `faults.Run`. **A test that calls a wrapped object or `faults.Point` elsewhere must move that call into `faults.Run`.** A second call after it, to check that the code still works, no longer fails for correct code
- `Property.ForAllFaults` fails when no call could fail, for example because `faults.Wrap` is missing, and when the test doesn't wait for `faults.Run`. Such a test passed without testing anything. Inside a property, some examples may have no such call, but not all of them
- CON112 also reports a `faults.Run` with an async function that isn't awaited, as an error
- `ConjectureSettings.Logger` writes to the output of the running test when nobody sets it. `Property.ForAll`, `Property.ForAllEqual` and the others wrote nothing in a `[Fact]`, `[Test]` or `[TestMethod]`, so the line that says that a [known bug may be fixed](https://ommundsen.dev/Conjecture/articles/how-to/find-several-bugs.html#see-when-a-known-bug-is-fixed) went unnoticed. `Logger = NullLogger.Instance` keeps the old behavior

### Added

- **Records, classes and structs without any attribute** work as parameters of a `[PropertyTest]` and in `Strategy.For<T>()`, also from other projects. So do abstract classes and interfaces, generic types, and types that contain themselves. The source generator in the test project writes the strategies: [How to generate values of your own types](https://ommundsen.dev/Conjecture/articles/how-to/use-source-generators.html)
- `[DefaultStrategy]` on an `IStrategyProvider<T>` in the test project makes all tests use it for that type, also inside other types. Its `Create` can start from the generated strategy, with `Strategy.For<T>(c => c.Override(...))`. CON314 reports one that can't be used
- `[assembly: GenerateStrategy<T>]` generates a type that only generic code uses
- When a constructor refuses a generated value, the failure shows the call, such as `new Percent(value: 101)`, and how to limit the values. It showed only the type of the exception
- `Strategy.CallChains` generates [chains of calls](https://ommundsen.dev/Conjecture/articles/how-to/test-chains-of-calls.html), such as LINQ queries or the calls of a fluent API. The types decide which call can follow which. A test can run the same chain on two implementations, and a failure shows the shortest chain as C#, such as `start.Skip(1).Take(1)`
- `Strategy.ElementOfOrNull` also takes value types, such as a list of `int` ids
- The summary of a passing test says when a collection or string could have been larger than the 100,000 items or characters that Conjecture makes at most
- `Property.ForAllSizes` fails when [a call never ends](https://ommundsen.dev/Conjecture/articles/how-to/test-for-slowness.html#find-calls-that-never-end), and shows the few items that cause it. It waited forever, without a message. The limit is 30 seconds for each call

### Changed

- A failure shows only the first 100 items of a collection with more than 1,000, and the start of a text with more than 10,000 characters
- A failing list with tens of thousands of items shrinks much faster. One that needs 50,000 items took a minute and got no smaller. Now it takes under 20 seconds, and has exactly 50,000 zeros
- A message with several failures ends with a line that says that the stack trace or exception after it is from failure 1

### Fixed

- `faults.Wrap` in `Property.ForAllFaults` refuses an interface that it can't implement, such as one with a method that takes a `Span<T>`, and says which member is the reason and [what to do instead](https://ommundsen.dev/Conjecture/articles/how-to/test-clean-up-after-failures.html#classes-that-cant-be-wrapped). A call to such a method ended in `InvalidProgramException`. When a wrapped object returns such an interface, it isn't wrapped, so its calls work but never fail
- A failure inside a compiled expression, such as a query of EF Core, shrinks fully. The compiled method gets another name each time, so the same bug looked like a different one, and `ReportMultipleBugs` could show it up to 5 times
- On a busy machine, `Property.ForAllSizes` could say that a method fills the stack, although the method limits how deep it goes. The check stopped before it reached that limit
- In rare cases, `Property.ForAllSizes` called a fast method slow when a large input no longer fit in the cache of the processor. It now confirms the result with an even larger input
- A test could fail with `<InvalidOperationException>` as its value when a `Where` filter in `Strategy.Compose` rejected 200 values in a row. The same happened to generated sets, dictionaries and linked data in `Strategy.Compose` that ran out of distinct values, and to `Strategy.NotMatching` and `Strategy.Matching`. That example is now skipped, also when the code in `Strategy.Compose` catches the exception
- A value that was generated after a slow one from `Strategy.ReDoSStrings` made the test fail with `<InvalidOperationException>`
- `Property.ForAllSizes` failed when its strategy found no value for one item. It now tries again
- `Strategy.Matching` gave texts that don't match for some patterns, such as `(?m)^a$`, `(?x) a b`, `[a-z-[aeiou]]`, `[^]a]`, `\101`, `(a)?(?(1)b|c)` and `a$b`. .NET now checks every text. A pattern that matches nothing skips its examples
- `Strategy.Matching` threw a `FormatException` for `a{`, and found no text for patterns such as `(?=ab)a` and `(?<=a|b)c`
- In rare cases, shrinking a failure stopped too early because of an error in Conjecture, for example with nested lists from `Strategy.Recursive`
- `Property.ForAllEqual` took seconds to compare sets or dictionaries with 1,000 items in another order. The time now grows with the number of items, except for sets of items without an `Equals`, such as arrays
- An exported reproduction wrote a `byte`, `short` or similar number in an `object` as an `int`. It now writes `(byte)5`

---

## [0.42.0] — 2026-12-28

### Breaking changes

- `Property.ForAllSizes` takes a `GrowthOptions` instead of `settings` and `allowDeepCalls`. It has only what `ForAllSizes` uses, so CON119 is gone:

  | Before | Now |
  |---|---|
  | `settings: new() { Seed = 1 }` | `options: new() { Seed = 1 }` |
  | `allowDeepCalls: true` | `options: new() { AllowDeepCalls = true }` |

- `Strategy.DateOnlyValues()` and `Strategy.TimeOnlyValues()` are now `Strategy.DateOnlys()` and `Strategy.TimeOnlys()`, like `Strategy.DateTimes()` and `Strategy.TimeSpans()`
- A collection or string gets at most 100,000 items or characters above its minimum, however high the maximum is. `[StrategySize(0, int.MaxValue)]` ran without end
- A failing test can take up to 5 seconds longer and show several failures, because it now looks for [more than one bug](https://ommundsen.dev/Conjecture/articles/how-to/find-several-bugs.html). A test that counts its own runs after a failure can give another count. `ReportMultipleBugs = false` keeps the old behavior

### Added

- `Strategy.Permutations(values)` puts values in a random order, to test that the order doesn't matter. A failing example shrinks toward the given order
- `Strategy.Subsets(values)` picks some of the values, each at most once and in the same order. A failing example shrinks to the ones that it needs
- `Strategy.OneOf((9, validOrders), (1, cancelledOrders))` picks some strategies more often than others
- A build at night can test for longer than one on every push, without changing the code: `CONJECTURE_DURATION_SECONDS=60` repeats each property with new seeds for a minute. The seed of a failure also finds it in a short run. For one property, set `[PropertyTest(DurationSeconds = 10)]` or `ConjectureSettings.Duration`: [How to test longer in CI](https://ommundsen.dev/Conjecture/articles/how-to/test-longer-in-ci.html)
- `Property.ForAllEqual` checks that [old and new code give the same answers](https://ommundsen.dev/Conjecture/articles/how-to/compare-old-and-new-code.html), for example after refactoring. It compares results and exceptions, also inside of records, collections and classes without `Equals`, and shows the first difference for the smallest input
- [More types](https://ommundsen.dev/Conjecture/articles/reference/generate-for.html#supported-types) work as a test parameter, in `Strategy.For<T>()` and in a `[GenerateStrategy]` type, without a provider: sorted, immutable, frozen, concurrent and read-only collections, `Queue`, `Stack`, `LinkedList`, `Memory`, `KeyValuePair`, and the JSON types, such as `JsonElement` and `JsonObject`. The collections also work with `[StrategySize]` and `[Example]`
- [Linked data](https://ommundsen.dev/Conjecture/articles/how-to/generate-linked-data.html), such as customers with orders that refer to them. `Strategy.ListsLinkedTo` makes items that belong to a parent, or to one of each of two lists, and `Strategy.ListsLinkedToEarlier` makes items that refer to earlier ones, such as employees with a manager
- `Strategy.Lists` takes a `distinctBy`, such as `c => c.Id`, for lists without two equal ids
- `Strategy.ElementOfOrNull` picks an element, or `null`. It also works for an empty list
- `Property.ForAllFaults` checks that code [cleans up after an exception or a cancellation](https://ommundsen.dev/Conjecture/articles/how-to/test-clean-up-after-failures.html). It runs a test once for each call to a wrapped object, with that call failing. It finds data that is saved halfway, connections that stay open and locks that are never released
- A failing test shows [each different failure](https://ommundsen.dev/Conjecture/articles/how-to/find-several-bugs.html), up to 5, with its own smallest example. After the first failure, the other examples run too, for at most 5 seconds. `ReportMultipleBugs = false` stops at the first one, as before
- `Property.KnownBug` [skips a bug that you can't fix yet](https://ommundsen.dev/Conjecture/articles/how-to/find-several-bugs.html#skip-a-bug-that-you-know), by its input or its exception, so that the test finds the next one. The summary says when the bug may be fixed
- The build reports a `[StrategySize]` or `[StrategyStringLength]` with a minimum above the maximum, a negative one, or on a type that it doesn't work for, as error CON120. It only failed when the test ran, and a member of a `[GenerateStrategy]` type ignored the wrong type

### Changed

- When an item in one list refers to an item in another by its position, such as with `Strategy.ElementOf(customers)`, shrinking keeps that link while it removes other items. An example with two linked customers kept customers that didn't matter in about 1 of 5 failures
- Numbers in the items of a list shrink to increasing ones where that still fails, such as the ids 1, 2, 3
- An object that contains itself is shown only once in a failure, with `…` for the second time. It was repeated up to five levels deep
- The file with the saved example of a failing test can have several examples, one for each different failure

### Fixed

- `Property.ForAllSizes` no longer fails a method that calls `RuntimeHelpers.EnsureSufficientExecutionStack()` when the method or the test catches the exception
- `Property.ForAllSizes` no longer ends the test run when a method that calls itself needs much of the stack for each call, such as 8 KB. It reports the method, as it does for others. A method that never stops calling itself still ends the test run
- The message of `Property.ForAllSizes` agrees with its own table. It could say that twice as many items take 2.9 times as long, below two rows that say 4 times
- A `[PropertyTest]` that stops early because it repeats `Property.ForAllSizes` says so in its output, and that `[Fact]`, `[Test]` or `[TestMethod]` is enough. It said only `Tested 35 examples.`
- A failing `BigInteger`, `Int128` or `UInt128` shrinks fully. Most tests that fail from 1000000000000 up stopped at 9223372036854775808
- A reproduction file has the value of an `ISet`, `Queue`, `Stack` or immutable or read-only dictionary, instead of `default!`
- A failure with a `List<object>` that contains itself no longer ends the test process with a stack overflow
- Writing a [reproduction](https://ommundsen.dev/Conjecture/articles/how-to/export-repros.html) no longer takes very long for objects that contain each other

---

## [0.41.0] — 2026-12-28

### Breaking changes

**Build your tests again after the update,** and read this list, because the build doesn't report these changes.

- An `int[]`, `byte[]` or `string[]` without a strategy of its own has 0 to 100 items, like every other array, list, set and dictionary. An `int[]` and a `byte[]` had up to 32, and a `string[]` up to 16. This also covers `Strategy.For<int[]>()` and members of a `[GenerateStrategy]` type. A slow test can keep the old limit with `[FromMethod]` and `Strategy.Arrays(Strategy.Integers<int>(), maxSize: 32)`. **Seeds give other examples than before** for tests with these arrays
- A relative `ReproductionPath` starts at the project folder, as `ExamplesPath` does. It started at the working directory, so `dotnet test` put the files in the output folder, where a clean build can delete them. The default is still `.conjecture/repros/`. **If you set another relative path,** start a folder in it with a dot, such as `.repros/`, or the next build of the project compiles the files as well. A CI step that uploads the files needs the new path, and `include-hidden-files: true` for `actions/upload-artifact`
- `Property.ForAllSizes` also fails when a method calls itself for each item, because a large input then ends the process with a stack overflow. A test of a method that walks through a deep tree can fail now. If the input is never that deep, pass `allowDeepCalls: true`. The new parameter comes before `cancellationToken`, so code that was compiled with an earlier version must be compiled again

### Added

- `Property.ForAllSizes` finds [crashes from nested input](https://ommundsen.dev/Conjecture/articles/how-to/test-for-slowness.html#find-crashes-from-nested-input), such as a parser that calls itself for each `(`. The message shows the input, and how many items fill a stack of 1 MB
- The analyzer rule CON119 warns about a setting that `Property.ForAllSizes` ignores, such as `MaxExamples`
- `[StrategySize(1, 10)]` limits the number of items of an array, list, set or dictionary, for a test parameter or a member of a `[GenerateStrategy]` type
- `BigInteger` and `TimeZoneInfo` work as a test parameter, in `Strategy.For<T>()` and in a `[GenerateStrategy]` type, without a provider. `[StrategyRange]` works for `BigInteger` too

### Changed

- `Property.ForAllSizes` also tries an item that is repeated between other ones. It now finds most methods that are slow for a long run of spaces but trim their text first. A test takes up to about a second longer
- A `[PropertyTest]` without parameters that calls `Property.ForAllSizes` stops after about 30 seconds. It repeated the whole search for each of its 100 examples, which took many minutes. `[Fact]` is still the better choice, because one search is usually enough
- A failing test that got no generated values, such as a `[PropertyTest]` without parameters, isn't run again to look for a smaller example
- When only the lowest or highest value that a strategy makes fails, the remark says `only this value fails`. It said `fails up to 2020-01-01`

### Fixed

- `Property.ForAllSizes` no longer calls a fast method exponential when a few of its items cost much more work than others. It happened in about 1 of 20 tests of such methods
- When the `ToString` of a value throws, a failure shows what is inside the value, such as `Money { cents = 0 } (ToString threw InvalidOperationException)`. It showed only `<InvalidOperationException>`. The same is true for a formatter in `FormatterRegistry`
- CON112 names the method that needs an `await`, such as `Property.ForAllSizes`. It always said `Property.ForAll`
- `[StrategyRange]` on an `Int128?`, `UInt128?` or `Half?` member of a `[GenerateStrategy]` type works. It was ignored
- A failing dictionary that depends on the sum of its values shrinks to one entry more often. The same is true for a collection of records or tuples

---

## [0.40.0] — 2026-12-28

### Fixed

- A failing test with a collection inside a collection, such as a `List<string>`, shows its failing example and seed again. In 0.39.0 and 0.39.1 it often showed only `ArgumentException: Offset and length were out of bounds`
- An error inside Conjecture while it simplifies or explains an example no longer hides the failing example and its seed. The message shows the smallest example found so far, and asks you to report the error
- CON101 no longer warns about filters that keep about half of the values, such as `n % 2 == 0`
- `Property.ForAllSizes` could fail fast code when its input was spread out in memory. Large inputs like that take longer for each item, because they don't fit in the cache of the processor. An input four times as large now has to confirm such a result
- The remarks of a failing value also cover a record or tuple that `from … select` or `Strategy.Compose` makes inside another one, such as `// Period.Days: fails from 20 up` for `select (Count: count, Period: (Start: start, Days: days))`. They left out those parts

### Added

- `Property.ForAllSizes` can test code that works on a tree, a graph or anything else that isn't an array: [How to test code for slowness](https://ommundsen.dev/Conjecture/articles/how-to/test-for-slowness.html)
  - `ForAllSizes(items, create, run)` makes the input from arrays of items, and searches for the ones that make it slow, such as sorted numbers for a search tree
  - `ForAllSizes(size => MakeDeepTree(size), run)` tests one kind of input that the test makes itself

### Changed

- Bugs where one period ends exactly when the next one starts are found much more often. With a date and a number of nights, 94% of the test runs find one instead of 39%. With a `DateTime` and a `TimeSpan`, it's 93% instead of 2%. Such failures also shrink to the shortest periods. **Seeds give other examples than before**
- `Property.ForAllSizes` finds slow regular expressions more often. It also finds slow code more often when the items are pieces of text. It takes a quick look at many long inputs that repeat a few items or a part of a string in the code under test, such as `<!--` from a pattern. A test usually takes 1 to 10 seconds
- When one item is slow on its own, a failure of `Property.ForAllSizes` names it more often, such as `"  " repeated`, instead of `sorted items`
- `Property.ForAllSizes` runs the method on a thread with a large stack. A method that calls itself for each item no longer ends the test run with a stack overflow

---

## [0.39.1] — 2026-12-27

### Added

- A failing object that was made with `from … select` or `Select` says which of its parts matter, such as `// Quantity: fails from 101 up`. Before, only `[GenerateStrategy]`, `Strategy.Compose`, `Strategy.Tuples` and `Zip` did

### Changed

- A failure of `Property.ForAllSizes` shows a few items of the slow input. When one item is slow on its own, it shows that instead, such as `' ' repeated`. Before, it could say only `sorted items`
- A failure of `Property.ForAll`, `ForAllParallel` or `ForAllSizes` shows once what the assertion threw. The message had it too, and test frameworks also show the inner exception. **`PropertyFailedException.Message` no longer has the assertion's text.** Code that reads it finds the text in `InnerException`
- The summary of a passing test and the remarks of a failing one use the names of tuple items: `pair.Count` instead of `pair.Item1`
- An impossible date, time or Guid in `[Example]`, such as `"2026-02-30"` for a `DateOnly`, is a build error (CON116). So is an impossible date or time in `[StrategyRange]` (CON117). They only failed when the test ran

### Fixed

- `Property.ForAllSizes` finds slow code that also does much work for each item, such as formatting a text before a slow lookup. It passed such code most of the time, above all as the first check of a test run. It now tries larger inputs when the result is unclear. A test takes a little longer: about 1 second, and up to 4

---

## [0.39.0] — 2026-12-27

### Breaking changes

**Build your tests again after the update.** An assembly that was built with 0.38.0 doesn't work with 0.39.0. Fix the errors with this table, and then read the list below it, because the build doesn't report those changes.

| If your code uses | Change it to |
|---|---|
| `minCodepoint`, `maxCodepoint` | `minCodePoint`, `maxCodePoint` |
| `preferDst` | `onlyDst`. It works as before: only zones with daylight saving time |
| `Strategy.Strings` with an alphabet and a code point | Only the alphabet: `Strategy.Strings("abc", minLength: 1)`. The code points were ignored. `Strategy.Strings(alphabet: "abc")` still works |
| `Strategy<IReadOnlySet<T>>` for `Strategy.Sets` | `Strategy<HashSet<T>>`, or `var` |
| `Strategy<IReadOnlyDictionary<TKey, TValue>>` for `Strategy.Dictionaries` | `Strategy<Dictionary<TKey, TValue>>`, or `var` |
| Two attributes that both choose the values of a parameter, such as `[StrategyRegex]` and `[StrategyStringLength]` (error CON115) | One of them, with the length in the pattern: `[a-z]{2,8}`. One of the two was ignored |
| `[StrategyRange]` with a limit that the type doesn't have, such as 300 for a `byte` or 0.5 for an `int` (error CON117) | A limit that the type has. The limit was moved without saying so. `[Range]` still does that, because it checks a value and doesn't make one |
| `[Example]` with a number that the parameter can't have, such as `"abc"` for a `decimal` or 300 for a `byte` (error CON116) | A value that fits. It only failed when the test ran |
| `Passed` or `FailureStepIndex` of `StateMachineRun` | Nothing: remove the check. A run that fails ends the example before the test gets it, so they always said that the run passed |
| `Override<TProperty>(…)` in `Strategy.For<T>(…)`, with the type written out | `Override(…)` without types, or with both: the type of the property and the type of the strategy's values |
| `new ExecutedStep<T>(…)`, or the same for `ShrinkStep`, `SeededStrategy` or `RecurringEventSeries`, and `var (state, label) = step` | Their properties, such as `step.State`. Make a `SeededStrategy` with `WithSeed`. They can get more properties later |
| `StrategyExtensionsInteractive` | `StrategyInteractiveExtensions`. `strategy.Preview()` doesn't need to change |
| A class that inherits from `ConjectureSettings` | `ConjectureSettings` itself. It is sealed |
| `Strategy.FromBytes`, `ConjectureSettingsAttribute.Apply`, `TextHistogram` or `new ForConfiguration<T>()` | Nothing replaces them, because only Conjecture had a use for them. `Histogram()` on a strategy and `Strategy.For<T>(…)` are still there |
| The names `s`, `strategy` or `seeded` for the first argument of a method such as `NearLeapDay` or `Sample`, or `sourceFile` and `sourceLine` of `[PropertyTest]` | `source`, `sourceFilePath` and `sourceLineNumber` |

These changes can make a test behave differently:

- **Setup and cleanup run for each example** with xUnit v3 and NUnit, as they already did with MSTest. xUnit makes a new instance of the test class for each example, and NUnit runs `[SetUp]` and `[TearDown]`. Before, all examples shared one setup, so what one example changed could make the next one fail. **Move slow setup to a class fixture or `[OneTimeSetUp]`**, and don't keep values in fields from one example to the next
- **`Property.ForAll` awaits an assertion that returns `ValueTask` or `ValueTask<bool>`.** Before, a method that returns `ValueTask` could be passed, and the property passed even when it failed. Such a test can start to fail, and is then right
- **Default strings also have line breaks and tabs,** in some of the half that isn't plain ASCII. If your code only takes text on one line, use `Strategy.Strings(StringCharacters.Printable)`
- **Seeds give other examples than before,** so a test can find a bug that it missed. Saved examples of default strings can stand for another text, and are deleted if that one passes
- **The `Near…` methods for dates and times keep the limits of their strategy.** `Strategy.DateOnlyValues(from, to).NearLeapDay()` stays between `from` and `to`. It could give a day in the year 2112. They throw an `ArgumentException` if nothing within the limits is near
- **Some errors have another type,** which matters if your code catches them. Wrong limits always throw an `ArgumentOutOfRangeException`, also for `Doubles`, `Floats`, `Halves` and `Integers` with `BigInteger`. They threw an `ArgumentException`. `Sample()` throws a `ConjectureException` when a strategy finds no value. It was an internal exception. In `Strategy.For<T>(…)`, a selector for `Override` that isn't a property of the type throws an `ArgumentException` instead of an `InvalidOperationException`. That includes `x => x.Customer.Name`, which set another property or none

### Added

- `[ExamplesFromMethod(nameof(Orders))]` runs the examples that a static method returns, so records and other types that an attribute can't hold can be examples too. For several parameters, the method returns tuples. The build reports a method that doesn't fit as error CON116
- A build warning, [CON118](https://ommundsen.dev/Conjecture/articles/reference/analyzers.html#con118-sample-or-stream-inside-a-property), for `Sample()` and `Stream()` inside a property, a strategy or a state machine. They pick values that Conjecture doesn't know about, so a seed doesn't repeat them and a failure doesn't get smaller. A code fix turns `var x = strategy.Sample();` in a `[PropertyTest]` method into a parameter
- `Property.ForAllSizes` finds code that gets slow too fast as its input grows, such as a loop inside a loop, or a regular expression with catastrophic backtracking. It runs a method with larger and larger arrays, and also searches for the ones that are slow: [How to test code for slowness](https://ommundsen.dev/Conjecture/articles/how-to/test-for-slowness.html)
- With xUnit v3 and NUnit, the test output says when setup and cleanup take most of a property's time, and how to run the slow part once
- The documentation says what an update can change from 1.0 on, and how long a seed works: [Versions and compatibility](https://ommundsen.dev/Conjecture/articles/reference/versions.html)
- The build reports a `[StrategyRange]` that doesn't fit its type as error CON117
- `[Example(new[] { "a", "b" })]` compiles, and gives one array
- The summary of a passing test shows what is in records, tuples and other objects, such as `order.Quantity: 1 to 1000`, and the first and last date or time
- A failing record or tuple says which of its parts matter: `// Quantity: fails from 101 up; Id, Day: every value tried fails`
- `Strategy.Strings` takes the kind of characters by name: `StringCharacters.Text` is the default, `Printable` leaves out line breaks and tabs, `PrintableAscii` gives ASCII only, and `WithControl` adds `\0` and other control characters
- Properties find more bugs that need two values to fit each other, such as overlapping periods, two equal amounts, or names that differ only in case. In half of the examples, many values are equal or close to an earlier one. [Values close to earlier ones](https://ommundsen.dev/Conjecture/articles/reference/strategies.html#values-close-to-earlier-ones) has the details
- Some strings have texts and characters from the code under test between others, such as `a<b,>`. Before, only a whole string could be a text from the code

### Changed

- `Override` in `Strategy.For<T>(…)` takes a strategy of a more specific type, such as `Strategy.Lists(…)` for an `IReadOnlyList<int>`
- `.NearDstTransition(zone)` keeps the values as they are when the zone never changes its time. It gave values near 1970
- Failure messages show a character that comes 50 times or more in a row as `new string('a', 1000)`
- With NUnit, a property's name no longer has default values in it: `Total_is_right` instead of `Total_is_right(0,null)`, which looked like the failing values
- When an example takes longer than the deadline, the message shows its values and the seed

### Fixed

- A repeated emoji in a failing string shrinks to plain characters when the bug doesn't need the emoji, such as `"! !"` instead of `"😀 😀"`
- Values that must stay close to each other shrink together. Two overlapping dates took thousands of runs, and now about a hundred
- `Strategy.DateTimeOffsets(min, max)` keeps its limits when they have an offset from UTC
- An override for a collection member with an interface type, such as `IReadOnlyList<int>`, no longer throws an `InvalidCastException`
- `Strategy.Matching` and `Strategy.RecurringEvents` throw an `ArgumentNullException` for `null`. It was a `NullReferenceException`, sometimes later
- With NUnit, a state machine or `Property.ForAll` that fails with an NUnit assertion shows only the smallest example. It listed the failures of every example that was tried while shrinking, which could be thousands of lines
- The steps of a state machine show the state after each step, also when commands change the same state object. They all showed the last state
- With MSTest, properties report how long they took
- Failure messages leave out the stack frames of NUnit and of Conjecture's own strategies
- A type with `[GenerateStrategy]` works with a `[Range]` whose limits are outside of the type, such as `[Range(0, double.MaxValue)] decimal`. It threw an `OverflowException` in 0.38.0
- Errors about limits show dates and numbers the same on every machine
- Messages say `1 example`, not `1 examples`
- The documentation was checked against the code from start to end. Samples now compile and do what the text says, and outdated pages are corrected

---

## [0.38.0] — 2026-12-27

### Added

- `[Example]` can have values for `decimal`, dates, times, `Guid`, `Uri` and other types with a `Parse` method, and collections, such as `[Example("2026-02-28", 9.99, new[] { 1, 2, 3 })]`
- `[StrategyRange]` works with dates, times and all number types, such as `[StrategyRange("2026-01-01", "2026-12-31")]`
- `[StrategyRegex]` has `UnicodeCoverage`, like `Strategy.Matching`
- The build reports a `[From<T>]` or `[FromMethod]` that doesn't fit its parameter as error CON115, and an `[Example]` that doesn't fit the parameters as error CON116

### Changed

- `[Sample]` is now called `[Example]`. The old name is gone, so tests that use it don't compile: replace `[Sample(` with `[Example(`, and `SampleAttribute` with `ExampleAttribute`
- `StrategyRangeAttribute.Min` and `Max` are `object`, because the limits can be integers, decimals or text. Tests that only use the attribute don't need to change. Code that reads the limits must convert them, such as with `Convert.ToDouble(range.Min)`, and must be compiled again
- Patterns give printable ASCII for `.`, `[^a]`, `\D`, `\W` and `\S` too, unless you ask for `UnicodeCoverage.Full`. With `Full`, half of the strings are ASCII. Seeds give other examples
- About half of the default strings have letters of other languages or emoji, as the documentation said. It was a quarter, and few had emoji
- With xUnit, a failing property throws the public `Conjecture.PropertyFailedException`, like `Property.ForAll`. It was a type of the same name in `Conjecture.Internal`, so change code that catches that one
- A test that can't run, such as one with a parameter that has no strategy, fails with a `ConjectureException` that says so. It looked like a counterexample
- The playground explains its results to people who are new to property-based testing. It shows the simplest failing values first, and says what a pass or a failure means, why a handwritten test can miss the bug, and what to try next

### Fixed

- `[StrategyRange]` keeps large `long` and `ulong` limits exactly
- `[Example(null)]` gives one `null`. It threw a `NullReferenceException`
- `Strategy.Strings(minCodepoint: 0x1F600)` works without a maximum. It threw an `ArgumentOutOfRangeException`
- Patterns no longer give half of a surrogate pair
- A `TimeSpan` that doesn't matter for a failure shrinks to zero. It shrank to `TimeSpan.MinValue`
- In a browser, `Property.ForAllParallel` reports races only when there are any. It compared the clocks of different threads, which aren't the same there

---

## [0.37.0] — 2026-12-27

### Added

- With MSTest, the build reports a property that MSTest can't run, such as one that returns `bool`, as error CON114. MSTest ran none of the project's tests because of it, and the build didn't say so

### Changed

- `Strategy.Strings()` and `string` parameters have some letters of other languages and emoji in half of the strings, because ASCII hides bugs. Tests that passed can fail now, and seeds give other examples. `Strategy.Strings(maxCodepoint: 126)` gives ASCII only
- `minCodepoint` and `maxCodepoint` of `Strategy.Strings` are `int?`, and `null` is the new default. Code that calls it must be compiled again, but doesn't need to change
- `Property.ForAllParallel` shrinks a race in fewer attempts
- Failure messages start with the smallest failing example. The one that failed first comes last
- The test output no longer says how long generating and shrinking took. These log events now have the level Debug
- The summary shows a rare label as a count, such as `3 of 1000 examples`, and one that never came up as `never`
- The summary shows the lengths of strings and collections that are all long, such as `password: 8 to 20 characters`. It said `more 100%`
- With xUnit, a failure shows its message once, and its stack trace leaves out Conjecture and reflection
- With xUnit, a property is named like a fact, with its class: `Shop.Tests.OrderTests.Total_is_positive`
- `ExportReproduction` writes a whole file with a test class and one test attribute
- Failure messages show characters that can't be seen as escapes, such as `\0`, `\u200B` and half of a surrogate pair

### Fixed

- `Property.Maximize` and `Property.Minimize` do nothing for a `[Sample]`. The test failed
- `ExportReproduction` writes a file when a strategy or the invariant of a state machine throws. It has the values, the steps and the exception as comments
- `ExportReproduction` writes records, collections and other objects as C# that compiles. It wrote the text that `ToString` gives
- With xUnit on Microsoft.Testing.Platform, `dotnet test --output Detailed` shows the output of a property, with what it tested
- With xUnit, `[Trait]` and `Timeout` work on a property. Both did nothing
- `Strategy.FromBytes` never returned for some types when the buffer was too short
- Long Unicode strings shrink in about a second. They often took the whole minute, and ended with emoji that had nothing to do with the failure
- `UnicodeCoverage.Full` works for `\d`, `\w` and `\s`. They only gave ASCII
- `Strategy.Matching` gave strings that don't match for `\D`, `\W`, `\S` and `[^\w]`, and for `\p{L}` inside `[...]`
- `Strategy.Matching` understands escapes such as `\u00E6`, `\x41` and `\A`. It wrote them as text, such as `u00E6`

---

## [0.36.0] — 2026-12-27

### Added

- Tests try the constants in the code that they call, such as 4096 for `if (size == 4096)`, or `"REFUND"`. Conjecture reads them from the compiled projects of your solution. `UseCodeConstants = false` turns it off
- More examples in the [playground](https://kommundsen.github.io/Conjecture/playground/), for state machines, custom strategies, regular expressions, targeting and `Property.ForAllParallel`. It also supports `[Sample]` and `[Fact]`
- The output of a passing test says what it was tested with, such as `items: empty 10%, 1 item 11%, 2 to 5 items 24%, more 55%`
- `Property.Label("x is in the list", items.Contains(x))` counts the examples of a kind that you name. With `atLeast: 0.1` the test fails when fewer than 10% are like that. It runs more examples first when the share is too low, so chance doesn't make it fail

### Changed

- With xUnit, Conjecture writes to the test output of every property. It only did for classes with a constructor parameter
- A seed gives other examples than before, and can give other examples after a constant in your code changes. Saved examples still work

### Fixed

- With MSTest, the output of a test has Conjecture's messages. They got lost
- With MSTest, an error from Conjecture itself is a normal test failure. The message asked you to report it to the author of the attribute
- `Property.Maximize` and `Property.Minimize` steer every number of a test. With two or more, usually only the first one moved, by 1 at a time

---

## [0.35.0] — 2026-12-27

### Added

- A failing test says which other values fail, such as `count = 1001  // fails from 1001 up` or `name = ""  // every value tried fails`. This runs the failing test about 25 to 200 more times, for at most 2 seconds. `ExplainFailures = false` turns it off
- [Playground](https://kommundsen.github.io/Conjecture/playground/) in the documentation: edit and run properties in the browser, without installing anything (#787)
- `Property.ForAllParallel` finds race conditions. It runs random commands on two threads against one object, and fails when no order of them gives the same answers one at a time (#786)

### Changed

- Failure messages show dates and times in full, such as `2024-02-29T12:30:00.0000001`, and dates, times and decimals look the same in every culture
- When the invariant of an `IStateMachine` fails, the inner exception of the failure is the one that it threw, not an `Exception` around it

### Fixed

- `[GenerateStrategy]` works on records and classes without parameters, such as `record ReadCount : StockCommand`. They gave CON200, or generated code that didn't compile (#785)
- `[GenerateStrategy]` works on an abstract type in the global namespace. The generated code didn't compile (#785)
- The failure message of a state machine has a seed and lists the steps, also when a command or the test body fails. It had no seed, or only the number of steps
- State machines shrink to far fewer steps when `Commands` depends on the state. A failure that needs 3 steps could end with 28
- A state machine run stops at the first step that fails. The commands after it still ran, and an exception from one of those hid the first failure
- When a strategy itself throws, the failure message shows the seed
- Calls to `Property.ForAll` without a cancellation token no longer give xUnit warning xUnit1051

---

## [0.34.0] — 2026-12-27

### Added

- How-to guides for JSON, binary serializers, `Span<byte>` parsers, configuration, message handlers, authorization policies and middleware (#765)

### Fixed

- `[StrategyRange]`, `[StrategyStringLength]` and `[StrategyRegex]` work on the parameters of a `[PropertyTest]`. They were ignored there. **On a parameter of another type, such as a range on a `string`, the test now fails**

### Changed

- Failing examples are saved in text files next to the test, such as `StackTests.Push_then_pop.conjecture.txt` beside `StackTests.cs`, instead of in a SQLite database under `bin/`. **Commit the files, or add `*.conjecture.txt` to your `.gitignore`.** Examples saved by earlier versions are not read
- The setting `UseDatabase` is now `SaveExamples`, and `DatabasePath` is now `ExamplesPath`. **Rename them.** `ExamplesPath` has no default value, and a relative path starts at the project folder instead of the output folder
- Inside `Strategy.Compose`, `ctx.Target` is now `ctx.Maximize`, and there is a `ctx.Minimize`. **Rename it.** They do the same as `Property.Maximize` and `Property.Minimize`
- `[PropertyTest]` on NUnit takes the path of the source file, which the compiler fills in. Rebuild your tests

### Removed

- The dependency on `Microsoft.Data.Sqlite`, the only one with native code
- The public constructors of `StateMachineRun` and `ShrinkTraceResult`. Only Conjecture makes these

---

## [0.33.0] — 2026-12-26

### Added

- Analyzer CON112 reports `Property.ForAll` without `await` as an error. The test passed before, even when the property was false. **Such a test no longer compiles**
- Many more types work as a `[PropertyTest]` parameter without an attribute: `decimal`, `char`, `Guid`, `DateTime`, tuples, and arrays, lists, sets and dictionaries of any supported type. `Strategy.For<T>()` and members of a `[GenerateStrategy]` type take the same types (#715)
- C# 15 unions are generated without an attribute, also when they contain themselves (#79)

### Fixed

- The analyzers and source generator work with .NET SDK 10.0.1xx. Its compiler skipped them (#714)
- A `[GenerateStrategy]` type with an unsupported member gives only warning CON202. The generated code didn't compile (#716)
- The code for a `[GenerateStrategy]` type that contains itself, or has a `Dictionary`, `HashSet` or `ImmutableArray` member, compiles
- `[StrategyRange]` on a `decimal` keeps its exact limits on .NET 11 (#717)
- CON109 warns only about parameter types without a strategy. It also warned about types that work, such as `int[]` (#715)

### Changed

- `Conjecture.Xunit.V3` works with `xunit.v3` 4.x, and no longer with 3.x. **Stay on 0.32.0 if you use `xunit.v3` 3.x** (#713)
- `[assembly: ConjectureSettings]` applies to `Property.ForAll` too, unless you pass settings
- Analyzer CJ0050 is now CON113, like the other rules. **Change the ID in your `.editorconfig` or `#pragma` if you use it**

### Removed

- Analyzer CON100, which warned about assertions in a `void` property. That is the normal style, and the message is better than for a `bool`

---

## [0.32.0] — 2026-12-26

### Added

- Strategies try the values that often break code: `0`, the smallest and largest value, `NaN`, midnight, leap days, blank strings, empty lists, repeated elements and more. A bug at `0` or `int.MaxValue` was almost never found in 100 examples, and now nearly always is. **Tests that passed may now find a bug, and a seed gives other examples than before**
- Shrinking is about 20 times faster. Over 34 typical bugs it runs the test 2,500 times instead of 54,000, and the slowest run of one went from 39,530 to 178
- Shrinking ends on smaller examples when the size of a list comes from another value, when two values must be equal, and when a strategy uses `Where`. Floating-point numbers get few decimals: `1001` instead of `1000.0000000000001`

### Fixed

- `true` shrinks to `false`. Booleans never got simpler before
- `Strategy.Integers(min, max)` with limits on both sides of zero covers the whole range. `Integers(-1, 1000)` never gave more than 500 before, and `Integers<int>()` never gave `int.MinValue`
- `Strategy.Doubles(min, max)` no longer gives infinity when the limits are far apart
- Shrinking a very large number, such as `ulong.MaxValue`, ends. It went on until the time limit before
- `Strategy.Sets` and `Strategy.Dictionaries` give a smaller collection when there aren't enough distinct values for the size they picked, as long as it has `minSize` elements. They discarded the example before
- `NearMidnight()` and `WithStrippedOffset()` no longer throw for the first and last date
- A test that uses `Property.Maximize` or `Property.Minimize` passes again once its bug is fixed. The saved example kept failing before (#756)
- Failure messages show the type and message of the exception that the smallest example throws. On xUnit v3 and MSTest it is also the inner exception (#757)
- `null` from `[From<T>]`, `[FromMethod]` or a registered provider reaches the test. A value from the default strategy took its place before (#758)
- xUnit v3 runs `InitializeAsync`, `DisposeAsync`, `Dispose` and before/after attributes for property tests, once for all examples. `Assert.Skip` skips the test, and `TestContext.Current` works (#759)
- `Property.Assume` works on MSTest. It failed the test before (#759)
- `Assert.Inconclusive` on MSTest and `Assert.Ignore` on NUnit skip the test, and `Assume.That` and `Assert.Pass` work inside NUnit properties (#759)
- NUnit messages no longer repeat the failed assertion of every example that was tried (#757)
- A failed `[Sample]` on MSTest shows its arguments (#757)
- Counterexamples show the elements of arrays and collections, also inside records and other types. They showed type names such as `System.Int32[]` before (#760)
- Shrinking stops after one minute and reports the smallest example so far. The message says so. An example that takes longer than the deadline no longer holds up shrinking (#761)
- Shrinking only keeps examples that fail with the same type of exception, thrown from the same place. It could report a different bug before (#762)
- `Strategy.Strings` gives valid strings for characters above U+FFFF, in a range or an alphabet, and skips surrogates (#763)

### Changed

- Strategies with a minimum and a maximum throw an `ArgumentException` when the limits are in the wrong order or a size is negative. **A strategy that quietly gave wrong values may now throw** (#764)
- `Strategy.VersionStrings` throws when a limit is above 9. It gave characters that aren't digits before (#764)

---

## [0.31.0] — 2026-12-25

### Added

- `IStateMachineAsync<TState, TCommand>` for stateful tests of services and databases. Failures list the smallest sequence of commands that still fails (#710)
- `Property.ForAll` is in `Conjecture.Core`, takes sync, async and `bool` assertions, and keeps the original failure as the inner exception (#710)
- `PropertyFailedException`, thrown by `Property.ForAll` when the property is false. `ConjectureException` now only means that the run was stopped (#729)
- `Strategy.Decimals(min, max, scale)` and `Strategy.RoundingModes()` in Core. Unlike `Decimal(…)` in Money, limits between two steps are respected (#711)

### Fixed

- `[assembly: ConjectureSettings]` now applies to every property test. It did nothing before, so **an attribute you already have starts to count**. A value on the test wins, also when it equals the default (#727)
- `Seed = 0` on a property test is a real seed. Leave `Seed` out for a random one (#727)
- `[StrategyRegex]` on a member of a `[GenerateStrategy]` type now gives strings that match the pattern. It did nothing before. (#728)
- A failing test with a `[From<T>]` or `[FromMethod]` parameter shows the smallest value that fails. It showed `Replay IR exhausted.` before. An example that such a strategy rejects is skipped, and no longer fails the test (#742)
- A failure that comes from the example database no longer says `Reproduce with: [PropertyTest(Seed = 0x0)]`, a seed that didn't reproduce it. It says to run the test again (#752)
- A property that rejects every example now fails. It passed before, without testing anything, so **a test that was green may turn red** (#741)
- The deadline counts each example, as the docs say, and not the whole run. The message names the limit (#741)
- Traces of property tests have the tags `test.name` and `test.class.name`, as the docs already said (#729)
- `SkewedClocks` and `NearDstTransition` give the same values when a seed is replayed later. They used today's date before (#747)
- `TimeZones(preferDst: true)` and `IanaTimeZoneIds(preferDst: true)` no longer return zones that gave up daylight saving time, such as Moscow (#747)

### Changed

- **All types are in the namespace `Conjecture`.** Replace `using Conjecture.Core;`, `Conjecture.Time`, `Conjecture.Regex`, `Conjecture.Xunit.V3`, `Conjecture.NUnit` and `Conjecture.MSTest` with `using Conjecture;`. The packages keep their names, and so do the trace source and the meter, `Conjecture.Core`. Only `ShrinkTrace` and its steps are apart, in `Conjecture.Interactive` (#730)
- **`[Property]` is now `[PropertyTest]`.** NUnit has its own `[Property]` and `Assume`, and the new names don't clash with them. You no longer need `using PropertyAttribute = …`. There are no aliases for old names (#731):

  | Old | New |
  | --- | --- |
  | `[Property]` | `[PropertyTest]` |
  | `Assume.That(…)` | `Property.Assume(…)` |
  | `Target.Maximize(…)`, `Target.Minimize(…)` | `Property.Maximize(…)`, `Property.Minimize(…)` |
  | `[Arbitrary]` | `[GenerateStrategy]` |
  | `[From<OrderArbitrary>]` | `[From<OrderStrategyProvider>]` |
  | `Database` | `UseDatabase` |
  | `Targeting` | `UseTargeting` |
  | `DeadlineMs` | `DeadlineMilliseconds` |
  | `ExportReproductionOnFailure` | `ExportReproduction` |
  | `ReproductionOutputPath` | `ReproductionPath` |

  Providers that Conjecture finds by name need the new ending too: `MoneyArbitrary` becomes `MoneyStrategyProvider`.

- The strategies in Core have names that are easier to find (#732):

  | Old | New |
  | --- | --- |
  | `Strategy.Just(value)` | `Strategy.Constant(value)` |
  | `Strategy.SampledFrom(values)` | `Strategy.ElementOf(values)` |
  | `Strategy.Nullable(strategy)` | `strategy.OrNull()`, now for reference types too |
  | `Strategy.StateMachine<Machine, State, Command>()` | `Strategy.StateMachineRuns(new Machine())`. All examples use the same machine |
  | `Strategy.Identifiers()` | `Strategy.IdentifierStrings()` |
  | `Strategy.Hosts()` | `Strategy.HostNameStrings()` |
  | `.Positive`, `.Negative`, `.NonZero` | `.Positive()`, `.Negative()`, `.NonZero()`, now for all number types |
  | `.NonEmpty` | `.NonEmpty()`, now for arrays, sets and dictionaries too |
  | `IPAddressKind.V4`, `V6` | `IPAddressKind.IPv4`, `IPv6` |
  | `inner:`, `keyStrategy:`, `valueStrategy:` | `elements:`, `keys:`, `values:` |

- The regex strategies follow the same names (#733):

  | Old | New |
  | --- | --- |
  | `Email()` | `EmailAddressStrings()`, or `Matching(KnownRegex.Email)` for the old values |
  | `Url()`, `Uuid()` | `UrlStrings()`, `GuidStrings()` |
  | `Ipv4()`, `Ipv6()` | `IPv4Strings()`, `IPv6Strings()` |
  | `Date()`, `IsoDate()` | `DateStrings()` |
  | `Time()`, `CreditCard()` | `TimeStrings()`, `CreditCardStrings()` |
  | `NotEmail()`, `NotUrl()`, `NotUuid()`, `NotIsoDate()`, `NotCreditCard()` | `NotMatching(KnownRegex.Email)`, and so on |
  | `KnownRegex.Uuid`, `Ipv4`, `Ipv6`, `IsoDate` | `KnownRegex.Guid`, `IPv4`, `IPv6`, `Date` |
  | `ReDoSHunter(pattern, maxMatchMs)` | `ReDoSStrings(pattern, maxMatchMilliseconds)` |
  | `RegexGenOptions.UnicodeCategories` | `RegexStrategyOptions.UnicodeCoverage` |

- The regex strategies are part of `Conjecture.Core`, so `Conjecture.Regex` gets no new version. Remove the package. (#743)
- The time strategies are part of `Conjecture.Core` too, so `Conjecture.Time` gets no new version. Remove the package. Core doesn't bring `FakeTimeProvider` along: the clock strategies work with any clock, and you pass a function that creates one. Add `Microsoft.Extensions.TimeProvider.Testing` to your test project if you use `FakeTimeProvider` (#747):
  - `ClockSet(3, maxSkew)` → `SkewedClocks(3, maxSkew, start => new FakeTimeProvider(start))`
  - `ClockWithAdvances(5, maxJump)` → `ClocksWithAdvances(5, maxJump, start => new FakeTimeProvider(start))`
  - `AdvancingClocks(maxJump)` → `Clocks(start => new FakeTimeProvider(start))`. The start is between 2000 and 2050
  - `TimeZone()` → `TimeZones()`, which now picks from zones that exist on every system. `IanaZoneIds` → `IanaTimeZoneIds`, `WindowsZoneIds` → `WindowsTimeZoneIds`
  - `NearLeapYear` → `NearLeapDay`, `RecurringEventSample` → `RecurringEventSeries`
  - A `TimeProvider` parameter no longer gets a value by itself. Use `[From<T>]` with your own provider
- `IStrategyFormatter<T>` is now `IValueFormatter<T>`. It and `IStrategyProvider<T>` show up in IntelliSense (#729)
- Generated code registers itself with `Conjecture.Generated.StrategyRegistry`, which replaces `GenerateForRegistry`, `ConjectureStrategyRegistrar` and `PartialConstructorContext`. Rebuild projects that have `[GenerateStrategy]` types (#729)
- `[assembly: ConjectureSettings]` also takes `Seed`, `DeadlineMilliseconds`, `ExportReproduction` and `ReproductionPath` (#727)
- `Conjecture.Core` now holds everything from Core.Abstractions, Testing.Abstractions and Interactive, so those packages get no new versions. (#711)

### Removed

- `MaxStrategyRejections`, which never had any effect. `Where` still gives up after 200 rejected values (#741)
- Types and members that only Conjecture's own packages used are no longer public: `IPropertyTest`, `IReproductionExport`, `TestOutputLogger`, `BuiltInFormatters`, `StateMachineFormatter<T>`, `UnsatisfiedAssumptionException`, `ConjectureSettings.TestName` and `TestClassName`, and the constructors of `Strategy<T>` and `ConjectureException`. Build strategies with `Strategy.Compose` or LINQ, and reject examples with `Property.Assume` (#729)
- `.conjecture/settings.json`, which never had any effect, and `ConjectureSettings.From` (#727)
- These packages get no new versions, so that Conjecture can focus on the engine (#701). Published versions keep working, and the code stays available at tag `v0.30.0`:
  - Aspire, Aspire.Abstractions, Aspire.EFCore and Aspire.Http (#703)
  - AspNetCore, EFCore and AspNetCore.EFCore (#704)
  - Http, Grpc, Messaging, Messaging.AzureServiceBus and Messaging.RabbitMq (#705)
  - JsonSchema, JsonSchema.Abstractions, OpenApi and Protobuf (#706)
  - FSharp and FSharp.Expecto (#707)
  - Mcp, Formatters and LinqPad (#708)
  - Xunit, for xUnit v2, and TestingPlatform. Use Xunit.V3 instead (#709)
- Money. `Strategy.Decimals(min, max, scale)` and `Strategy.RoundingModes()` are in Core. The currency and culture lists are gone (#711)
- Interactions and Interactions.Abstractions. Use `IStateMachineAsync` instead of `InteractionStateMachine`, and `Property.ForAll` without an interaction target (#710)
- `IOutputFormatter`, which only the removed packages used (#708)

---

## [0.30.0] — 2026-12-25

**Upgrading can turn passing tests red.** Properties that return `false` used to pass on xUnit and Microsoft Testing Platform. If a test fails after the upgrade, its property was already false.

### Fixed

- Properties that return `false` now fail and shrink. Before, `bool`, `Task<bool>` and `ValueTask<bool>` results were ignored on xUnit v2, xUnit v3 and Microsoft Testing Platform, so false properties passed (#697)
- NUnit runs properties that return `bool`, `Task<bool>` or `ValueTask<bool>` instead of rejecting them (#697)
- NUnit finds properties in classes without `[TestFixture]`. Before, it skipped them without a failure
- Exceptions thrown late in a `ValueTask<T>` property are no longer lost (#697)
- `[Sample]` cases respect the return value too (#697)
- CON100 no longer suggests returning `bool` on MSTest, which rejects such tests (#697)
- Exported reproductions fail when a `bool`, `Task<bool>` or `ValueTask<bool>` property returns `false` (#719)
- `Strategy.WindowsZoneIds()` no longer returns time zones that the host can't resolve

### Dependencies

- Updated packages with known vulnerabilities, including SQLite, which every user of `Conjecture.Core` gets (#698)
- `Microsoft.Data.Sqlite`, `Microsoft.EntityFrameworkCore.*` and `Microsoft.Extensions.*` 10.0.7 → 10.0.16
- `Microsoft.Testing.Platform` 2.2.2 → 2.5.3
- `MSTest.TestFramework` 4.1.0 → 4.5.3
- `Aspire.Hosting` 13.3.0 → 13.6.5, with `YamlDotNet` 18.1.2
- `Grpc.Net.Client` and `Grpc.AspNetCore` 2.80.0 → 2.83.0
- `Microsoft.OpenApi` 1.6.29 → 1.6.31

---

## [0.29.0] — 2026-05-09

### Changed

**TestingPlatform** (`Conjecture.TestingPlatform`)
- `MtpLogger` output now routed via `StandardOutputProperty` and `StandardErrorProperty` — stdout and stderr are captured separately and surfaced in MTP-compatible runners
- Failure repro file attached as `FileArtifactProperty` — `.trx`-style repro artifact is surfaced directly in test results
- Bumped `Microsoft.Testing.Platform` to 2.2.2 (v2 breaking-change adaptations included)

### Dependencies

- `Aspire.Hosting.Testing` 13.2.4 → 13.3.0
- `Microsoft.SourceLink.GitHub` 10.0.201 → 10.0.203

---

## [0.28.0] — 2026-05-09

### Added

**Core** (`Conjecture.Core`)
- `Strategy.Indices(int maxValue)` and `Strategy.Ranges(int maxValue)` — generate `System.Index` and `System.Range` values bounded by `maxValue`
- `Strategy.Halves()` and `Strategy.Halves(Half min, Half max)` — generate `System.Half` (16-bit IEEE 754 float)
- `Strategy.Integers(BigInteger min, BigInteger max)` — ranged generator for `System.Numerics.BigInteger`; shrinks toward whichever bound is closest to zero
- `Strategy.Runes()` and `Strategy.Runes(Rune min, Rune max)` — generate `System.Text.Rune` across the full Unicode scalar range
- `Strategy.IPAddresses(IPAddressKind)`, `Strategy.IPEndPoints()`, `Strategy.Uris()`, `Strategy.EmailAddresses()`, `Strategy.EmailAddressStrings()` — network and email address strategies
- `Strategy.Compose<T>(Func<IGenerationContext, T>)` — compose a strategy from multiple child draws; `IGenerationContext` and `PartialConstructorContext` expose `Generate<T>`, `Assume`, and `Target`
- `SeededStrategy<T>` record and `StrategySamplingExtensions` — `.Sample()`, `.Sample(count)`, `.Stream()`, `.Stream(count)`, and `.WithSeed(seed)` extension methods on any `Strategy<T>`
- `SampleAttribute`, `StrategyRangeAttribute`, `StrategyStringLengthAttribute`, `StrategyRegexAttribute`, `StrategyMaxDepthAttribute` — data-annotation attributes for property customisation
- `FromMethodAttribute` — replaces `FromFactoryAttribute` (removed) to reference a factory method by name
- `ConjectureSettings.Database`, `.ExportReproductionOnFailure`, `.ReproductionOutputPath` — opt-in database caching and failure-reproduction export settings
- `IPAddressKind` enum (`V4`, `V6`, `Both`)

**Core.Abstractions** (`Conjecture.Core.Abstractions`) — new package
- `IStrategyFormatter<T>` — moved from `Conjecture.Core`; decoupled formatter contract

**Testing.Abstractions** (`Conjecture.Testing.Abstractions`) — new package
- `IPropertyTest` — moved from `Conjecture.Core`; decoupled property-test attribute contract including new `Database` member
- `IReproductionExport` — moved from `Conjecture.Core`; contract for `ExportReproductionOnFailure` and `ReproductionOutputPath`
- `TestOutputLogger` — `ILogger` implementation wrapping any `Action<string>` write-line delegate, with `FromWriteLine` factory

**Interactions.Abstractions** (`Conjecture.Interactions.Abstractions`) — new package
- `IInteraction`, `IAddressedInteraction`, `IInteractionTarget`, `InteractionStateMachine<TState>` — decoupled interaction contracts (previously lived in `Conjecture.Interactions`)

**JsonSchema.Abstractions** (`Conjecture.JsonSchema.Abstractions`) — new package
- `JsonSchemaNode` record, `JsonSchemaType` enum, `JsonSchemaParser` — decoupled JSON Schema IR; allows downstream packages to depend on the schema model without pulling in the generator

**Aspire.Abstractions** (`Conjecture.Aspire.Abstractions`) — new package
- `IAspireAppFixture` — moved from `Conjecture.Aspire`; decoupled fixture contract with `StartAsync`, `ResetAsync`, `WaitForHealthyAsync`, `DisposeAsync`, `HealthCheckedResources`, `MaxRetryAttempts`, `RetryDelay`
- `ISnapshotLabel` — marker interface for snapshot label types

**Aspire.Http** (`Conjecture.Aspire.Http`) — new package
- `AspireHttpProperty.RunAsync` — property runner combining an `IAspireAppFixture` with an `InteractionStateMachine<TState>` over HTTP
- `DistributedApplicationHttpTarget` — `IInteractionTarget` backed by a `DistributedApplication`, resolving `HttpClient` per resource name
- `HttpInteractionTraceReporter` — records HTTP interactions and formats a trace report

**Aspire** (`Conjecture.Aspire`)
- `AspireProperty.RunAsync` — new overload accepting a generic `InteractionStateMachine<TState>` and a `targetFactory`, superseding the old `AspireStateMachine<TState>` overload
- `AppLogTailFormatter.Format(DistributedApplication?)` — static helper formatting the tail of the distributed application log for failure output

**Aspire.EFCore** (`Conjecture.Aspire.EFCore`)
- `SnapshotTraceReporter` — records per-step snapshots and formats a structured report via `RecordSnapshot` / `FormatReport`

**Mcp** (`Conjecture.Mcp`)
- `suggest-strategy` recognises `Index`, `Range`, `Half`, `Int128`, `UInt128`, `BigInteger`, and `Rune`

**Test frameworks** (Xunit, Xunit.V3, NUnit, MSTest, TestingPlatform)
- `PropertyAttribute.Database`, `.ExportReproductionOnFailure`, `.ReproductionOutputPath` — new settings properties on all test framework `PropertyAttribute` types

**Time** (`Conjecture.Time`)
- `Strategy.CulturesByCalendar<TCalendar>()` — cultures whose default calendar is exactly `TCalendar`
- `Strategy.CulturesNonGregorian()` — non-Gregorian cultures (Hijri, Hebrew, Japanese-era, Persian, Thai-Buddhist)

### Changed

**Interactions** (`Conjecture.Interactions`)
- `CompositeInteractionTarget` and `Property.ForAll` overloads now accept `Conjecture.Abstractions.Interactions` types instead of the old concrete types in `Conjecture.Interactions`

**Grpc** (`Conjecture.Grpc`), **Http** (`Conjecture.Http`), **Messaging** (`Conjecture.Messaging`), **JsonSchema** (`Conjecture.JsonSchema`), **OpenApi** (`Conjecture.OpenApi`), **Protobuf** (`Conjecture.Protobuf`), **EFCore** (`Conjecture.EFCore`), **Money** (`Conjecture.Money`), **Time** (`Conjecture.Time`), **Regex** (`Conjecture.Regex`)
- Extension entry-point classes renamed from `Generate`-prefixed to `Strategy`-suffixed convention (e.g. `HttpGenerateExtensions` → `HttpStrategyExtensions`, `GenerateGrpc` → `GrpcStrategyExtensions`). New companion builder/accessor types introduced: `MessagingStrategies`, `DbStrategies`, `DbInteractionSequenceBuilder`

**Money** (`Conjecture.Money`)
- `MoneyStrategyExtensions` (née `MoneyGenerateExtensions`) adds `CulturesWithCurrency()` and `CulturesByCurrencyCode(string)` — filter cultures by associated ISO 4217 currency

### Removed

**Core** (`Conjecture.Core`)
- `FromFactoryAttribute` — use `FromMethodAttribute` instead
- `IPropertyTest`, `IReproductionExport`, `IStrategyFormatter<T>` — moved to `Conjecture.Testing.Abstractions` / `Conjecture.Core.Abstractions`

**Interactions** (`Conjecture.Interactions`)
- `IInteraction`, `IAddressedInteraction`, `IInteractionTarget`, `InteractionStateMachine<TState>` — moved to `Conjecture.Interactions.Abstractions`

**Aspire** (`Conjecture.Aspire`)
- `IAspireAppFixture`, `AspireStateMachine<TState>`, `Interaction` — moved to `Conjecture.Aspire.Abstractions`; `AspireStateMachine` superseded by the generic `InteractionStateMachine<TState>`

---

## [0.27.1] — 2026-04-28

### Added

**EFCore** (`Conjecture.EFCore`)
- `IDbTarget.ResetAsync(resourceName, ct)` — interface contract for resetting a target's data state for the named resource

**Aspire.EFCore** (`Conjecture.Aspire.EFCore`) — new package
- `AspireDbTarget<TContext>` — `IDbTarget` resolving a `DbContext` against an Aspire-managed resource via `ConnectionStringResolver`, with `CreateAsync` overloads taking either a `DistributedApplication` or a `ConnectionStringResolver`
- `AspireDbTargetRegistry` and `AspireDbFixtureExtensions.CreateDbRegistry` — registry of `IDbTarget`s with bulk `ResetAllAsync` and `IAsyncDisposable` lifetime
- `IDbTargetWaitForExtensions.WaitForAsync` (typed and `DbContext` overloads) — polls a predicate on the resolved context until satisfied or timeout
- `AspireEFCoreInvariants` — composite asserter over an `IInteractionTarget` writer and `IDbTarget`:
  - `AssertIdempotentAsync` — replays an interaction and verifies row count is stable within an eventual-consistency window
  - `AssertNoPartialWritesOnErrorAsync` — asserts a failing interaction leaves no row-count delta
- `AspireEFCoreInvariantException` — thrown on composite invariant violations
- `DbSnapshotInteraction` — addressed interaction record capturing `DbContext` state at a step boundary
- `AspireInteractionSequenceBuilder` — fluent builder mixing `Http`, `Message`, and `DbSnapshot` steps into a `Strategy<IReadOnlyList<IAddressedInteraction>>` for end-to-end Aspire scenarios

---

## [0.26.0] — 2026-04-27

### Added

**AspNetCore.EFCore** (`Conjecture.AspNetCore.EFCore`) — new package
- `AspNetCoreDbTarget<TContext>` — composite `IDbTarget` resolving a `DbContext` from an `IHost`'s service provider, with `ResetAsync` and `DisposeAsync` for per-property test isolation
- `AspNetCoreEFCoreInvariants` — composite asserter combining HTTP and EF Core targets:
  - `AssertNoPartialWritesOnErrorAsync` — verifies failed HTTP requests do not leave partial DB state
  - `AssertCascadeCorrectnessAsync` — asserts DELETE on a root entity cascades correctly across navigations
  - `MarkIdempotent(predicate)` + `AssertIdempotentAsync` — fluent endpoint-marking + repeat-request invariant
- `AspNetCoreEFCoreInvariantException` — thrown on composite invariant violations

**EFCore** (`Conjecture.EFCore`)
- `EntitySnapshot` + `EntitySnapshotter.CaptureAsync` / `Diff` — typed snapshot of entity counts and primary keys for before/after comparison
- `EntitySnapshotDiff.ToReport()` — human-readable per-type delta with added/removed key listing
- `IDbTargetExtensions.Resolve<TContext>()` — typed accessor over `IDbTarget`
- `DbInvariantException` — base exception for EF Core invariant assertion failures

### Removed

**Core** (`Conjecture.Core`)
- `Generate.Constant<T>(value)` — alias removed; use `Generate.Just<T>(value)` instead (#587)

---

## [0.25.0] — 2026-04-27

### Added

**EFCore** (`Conjecture.EFCore`) — new package
- `PropertyStrategyBuilder.Build(IProperty)` — maps an EF Core `IProperty` to a primitive `Strategy<object?>` honouring nullable, `MaxLength`, `Precision`/`Scale`, and `ValueGenerated` (returns CLR default so EF assigns on insert)
- `EntityStrategyBuilder` — `IModel`-driven entity-graph builder with `WithMaxDepth(depth)` (default 2, aligned with `Generate.Recursive()`), `WithoutNavigation<T>(expr)`, and `Build<TEntity>()`; required navigations beyond depth bound reuse the first generated parent, optional reference navigations are nulled, collection navigations are emitted empty, owned types are inlined
- `Generate.Entity<T>(DbContext, int maxDepth = 2)` and `Generate.Entity<T>(Func<DbContext>, int maxDepth = 2)` — extension-block strategy factories on `Generate`
- `RoundtripAsserter.AssertRoundtripAsync` and `AssertNoTrackingMatchesTrackedAsync` — save → reload-from-fresh-context → deep-compare via `IProperty.PropertyInfo!.GetValue` (no cross-context attach); `RoundtripAssertionException` on mismatch
- `MigrationHarness.AssertUpDownIdempotentAsync` — applies migrations to head, snapshots `sqlite_master`, runs `IMigrator.MigrateAsync(rollbackTarget)`, re-applies to head, and throws `MigrationAssertionException` if the schema diverges (SQLite-only in v1)
- Layer-1 interaction surface: `DbInteraction` record + `DbOpKind` enum (`Add`, `Update`, `Remove`, `SaveChanges`, `Query`); `IDbTarget` interface + `InMemoryDbTarget` and `SqliteDbTarget` (the latter `IAsyncDisposable`)
- `Generate.Db.{Add<T>, Update<T>, Remove<T>, SaveChanges, Sequence}` — `Strategy<DbInteraction>` builders, plus `Sequence` returning `Strategy<IReadOnlyList<DbInteraction>>` for `InteractionStateMachine<TState>`
- `DbInvariantExtensions.{AssertRoundtripAsync, AssertConcurrencyTokenRespectedAsync, AssertNoOrphansAsync, AssertNoTrackingMatchesTrackedAsync}` — fluent assertions on `IDbTarget` mirroring `HttpInvariantExtensions` (orphan walk uses EF metadata + `FindAsync`; no raw SQL in production)

---

## [0.24.0] — 2026-04-27

### Added

**Aspire** (`Conjecture.Aspire`) — new package
- `IAspireAppFixture` — fixture seam for managing the lifecycle of a `DistributedApplication`, including `StartAsync`, `ResetAsync`, `WaitForHealthyAsync`, `HealthCheckedResources`, `MaxRetryAttempts`, and `RetryDelay`
- `AspireSessionLifetimeHandler` — Microsoft Testing Platform session lifetime handler that starts the Aspire app once per test session and disposes it on completion
- `Interaction` record — HTTP interaction payload (`ResourceName`, `Method`, `Path`, `Body`) for driving generated calls against Aspire-hosted resources
- `AspireStateMachine<TState>` — abstract state machine base for stateful Aspire properties; expose `Commands`, `InitialState`, `Invariant`, `RunCommand`, plus `GetClient(resourceName)` to resolve resource HTTP clients
- `AspireProperty.RunAsync` — runner that drives an `AspireStateMachine<TState>` against an `IAspireAppFixture` under `ConjectureSettings`

**Core** (`Conjecture.Core`)
- `Generate.Constant<T>(value)` — strategy that always produces the same value

---

## [0.23.0] — 2026-04-26

### Added

**AspNetCore** (`Conjecture.AspNetCore`) — new package
- `Generate.AspNetCoreRequests(host, client)` — entry point for generating HTTP requests against a live ASP.NET Core host
- `AspNetCoreRequestBuilder` — fluent builder: `ValidRequestsOnly()`, `MalformedRequestsOnly()`, `ExcludeEndpoints(predicate)`, `WithSetup(delegate)`, `FromOpenApi(doc)`, `Build()`
- `DiscoveredEndpoint` record — endpoint metadata (display name, HTTP method, route pattern, parameters, content types, auth requirement)
- `EndpointParameter` record — per-parameter descriptor (name, CLR type, binding source, required flag)

### Changed

**Core** (`Conjecture.Core`)
- `GenForRegistry` renamed to `GenerateForRegistry` for consistency with the `Generate` API surface
- `GenerateForRegistry` gains `IsRegistered(Type)`, `Register(Type, factory, boxedStrategy)`, and `ResolveBoxed(Type)`

---

## [0.22.0] — 2026-04-26

### Added

**Grpc** (`Conjecture.Grpc`) — new package
- `GrpcRpcMode` enum — `Unary`, `ServerStream`, `ClientStream`, `Bidi` RPC modes
- `GrpcInteraction` record — gRPC interaction payload implementing `IInteraction`, carrying `ResourceName`, `FullMethodName`, `Mode`, `RequestMessages`, `Metadata`, and optional `Deadline`
- `GrpcResponse` record — result envelope with `Status` (`Grpc.Core.StatusCode`), `StatusDetail`, `ResponseMessages`, `ResponseHeaders`, and `Trailers`
- `IGrpcTarget` — call-invoker seam (`GetCallInvoker`) for supplying gRPC channels to the runner
- `GrpcChannelTarget` — `IGrpcTarget` + `IInteractionTarget` backed by a `GrpcChannel`; accepts either a `GrpcChannel` or an address string
- `HostGrpcTarget` — `IGrpcTarget` + `IInteractionTarget` backed by a `Microsoft.Extensions.Hosting.IHost`, for in-process server tests
- `GenerateGrpc.Unary`, `GenerateGrpc.ServerStream`, `GenerateGrpc.ClientStream`, `GenerateGrpc.BidiStream` — strategy factories for all four gRPC streaming modes
- `GrpcInvariantExtensions` — fluent response-assertion helpers: `AssertStatusOk()`, `AssertStatus(expected)`, `AssertNoUnknownStatus()`
- `GrpcInvariantException` — thrown by invariant extensions on status-code violations

---

## [0.21.0] — 2026-04-26

### Added

**Messaging** (`Conjecture.Messaging`) — new package
- `MessageInteraction` record (`Destination`, `Body`, `Headers`, `MessageId`, `CorrelationId`) implementing `IInteraction` — service-bus / message-queue payload type for property tests built on the v0.20 `Conjecture.Interactions` foundation
- `IMessageBusTarget : IInteractionTarget` — pull-based receive (`ReceiveAsync`) plus explicit `AcknowledgeAsync` / `RejectAsync(requeue:bool)` for redelivery and dead-letter property tests
- `InMemoryMessageBusTarget` — deterministic reference adapter backed by `Channel<MessageInteraction>` per destination, suitable for the bulk of user tests and self-tests
- `Generate.Messaging.Publish(destination, bodyStrategy)` and `Generate.Messaging.Consume(destination)` strategy verbs (plus a full-control `Publish` overload accepting headers and correlation-id strategies). `MessageId` is generated deterministically so failed runs reproduce byte-for-byte under a fixed seed
- Body strategies compose with `Generate.FromProtobuf<T>()` and `Generate.FromJsonSchema(...)` from v0.21

**Messaging.AzureServiceBus** (`Conjecture.Messaging.AzureServiceBus`) — new package
- `AzureServiceBusTarget : IMessageBusTarget, IAsyncDisposable` over `Azure.Messaging.ServiceBus`
- `AzureServiceBusTarget.Connect(string connectionString)` static factory plus a `(IServiceBusClientAdapter client)` constructor for fakes
- Public seam interfaces (`IServiceBusClientAdapter`, `IServiceBusSender`, `IServiceBusReceiver`, `IServiceBusMessageAdapter`, `IServiceBusReceivedMessageAdapter`) so users can substitute custom client wrappers (e.g. `DefaultAzureCredential`-backed clients) without taking a dependency on the SDK in their tests
- `RejectAsync(requeue:true)` → `AbandonMessageAsync`; `requeue:false` → `DeadLetterMessageAsync`. Headers round-trip via `ServiceBusMessage.ApplicationProperties` (non-string values converted via `Convert.ToString(InvariantCulture)` rather than silently dropped)

**Messaging.RabbitMq** (`Conjecture.Messaging.RabbitMq`) — new package
- `RabbitMqTarget : IMessageBusTarget, IAsyncDisposable` over `RabbitMQ.Client` 7.x
- `RabbitMqTarget.Connect(connectionString)` (sync) and `RabbitMqTarget.ConnectAsync(connectionString, ct)` (async — preferred) static factories plus a `(IRabbitMqConnectionAdapter)` constructor for fakes
- Public seam interfaces (`IRabbitMqConnectionAdapter`, `IRabbitMqChannelAdapter`, `IRabbitMqMessageAdapter`, `IRabbitMqReceivedMessageAdapter`)
- `RejectAsync(requeue:true)` → `BasicNackAsync(requeue:true)`; `requeue:false` → `BasicNackAsync(requeue:false)`. Header values UTF-8 encode/decode through the AMQP `byte[]` wire form

**Mcp** (`Conjecture.Mcp`)
- `scaffold-messaging-property-test` MCP tool — generates a ready-to-fill `Property.ForAll(target, Generate.Messaging.Publish(...), ...)` test class. Parameterized by `framework` (xunit | xunit-v3 | nunit | mstest), `broker` (inmemory | azureservicebus | rabbitmq), `destination`, and `bodyType` (bytes | protobuf | jsonschema)

**Docs**
- Explanation: `messaging-property-testing.md` — concepts, shrinking semantics, two-tier test plan
- How-to: `test-messaging-with-inmemory.md`, `test-messaging-with-azure-service-bus.md`, `test-messaging-with-rabbitmq.md` (xUnit v3 examples)
- ADR 0061 — `Conjecture.Messaging` package design (pull vs push, body shape, shrinking pairs, per-adapter test strategy)

---

## [0.20.0] — 2026-04-25

### Added

**JsonSchema** (`Conjecture.JsonSchema`) — new package
- `Generate.FromJsonSchema(string jsonSchemaText)` — generate `JsonElement` values matching a JSON Schema document (text)
- `Generate.FromJsonSchema(JsonElement root)` — generate `JsonElement` values matching a parsed JSON Schema root
- `Generate.FromJsonSchema(FileInfo schemaFile)` — generate `JsonElement` values from a JSON Schema file
- `JsonSchemaType` enum — `None`, `Null`, `Boolean`, `Integer`, `Number`, `String`, `Array`, `Object`, `Any`

**OpenApi** (`Conjecture.OpenApi`) — new package
- `Generate.FromOpenApi(string filePath)` / `(FileInfo file)` / `(Uri url)` — load an OpenAPI document and obtain an `OpenApiDocument` for strategy construction
- `OpenApiDocument.PathParameter(method, path, name, maxDepth)` — strategy for a path parameter on a given operation
- `OpenApiDocument.QueryParameter(method, path, name, maxDepth)` — strategy for a query parameter on a given operation
- `OpenApiDocument.RequestBody(method, path, maxDepth)` — strategy for the request body on a given operation
- `OpenApiDocument.ResponseBody(method, path, statusCode, maxDepth)` — strategy for the response body on a given operation+status

**Protobuf** (`Conjecture.Protobuf`) — new package
- `Generate.FromProtobuf<T>(int maxDepth = 5)` — generate `JsonElement` values matching a Protobuf message type
- `Generate.FromProtobuf(MessageDescriptor descriptor, int maxDepth = 5)` — generate `JsonElement` values from a runtime Protobuf descriptor
- `ProtobufFieldStrategy` — public strategy backing Protobuf-driven generation

**Regex** (`Conjecture.Regex`)
- `Generate.Date()`, `Generate.Time()`, `Generate.Ipv4()`, `Generate.Ipv6()` — new built-in pattern strategies for ISO date, ISO time, IPv4, and IPv6 strings
- `KnownRegex.Date`, `KnownRegex.Time`, `KnownRegex.Ipv4`, `KnownRegex.Ipv6` — corresponding `Regex` accessors (source-generated via `[GeneratedRegex]`)

### Changed

**Regex** (`Conjecture.Regex`) — **binary breaking change**
- `KnownRegex.CreditCard`, `Email`, `IsoDate`, `Url`, `Uuid` migrated from `static readonly Regex` fields to `static partial Regex` properties decorated with `[GeneratedRegex]`. Source-level call sites are unchanged; existing compiled consumers must be recompiled.

---

## [0.19.0] — 2026-04-25

### Added

**Http** (`Conjecture.Http`) — new package
- `HttpInteraction` record — represents a single HTTP request interaction (resource name, method, path, optional body, optional headers)
- `IHttpTarget` interface — resolves an `HttpClient` by resource name for executing interactions
- `HostHttpTarget` — `IHttpTarget` implementation backed by `Microsoft.Extensions.Hosting.IHost` and a pre-configured `HttpClient`; implements `IAsyncDisposable`
- `HttpStrategyBuilder` — fluent builder for `Strategy<HttpInteraction>`; verbs `Get`, `Post`, `Put`, `Delete`, `Patch`; modifiers `WithHeaders`, `WithResource`, `WithBodyStrategy`
- `HttpGenerateExtensions` — surfaces `Generate.Http(resourceName)` via a C# 14 `extension(Generate)` block; a single `using Conjecture.Http;` is enough
- `HttpInvariantExtensions` — assertion helpers on `Task<HttpResponseMessage>`: `AssertNot5xx`, `Assert4xx`, `AssertProblemDetailsShape`; `Response(target)` extension on `HttpInteraction` to dispatch a request and return the response
- `HttpInvariantException` — exception type thrown when an HTTP invariant is violated

**Interactions** (`Conjecture.Interactions`) — new package
- `IInteraction` — base marker interface for interaction commands
- `IAddressedInteraction` — interaction with a `ResourceName` for routing to a named target
- `IInteractionTarget` — target that executes interactions and returns `object?` results
- `CompositeInteractionTarget` — fan-out target that routes `IAddressedInteraction` commands to named sub-targets by resource name
- `InteractionStateMachine<TState>` — abstract base for model-based interaction testing; implement `InitialState`, `Commands`, `RunCommand`, and `Invariant`
- `Property.ForAll<T>(IInteractionTarget, Strategy<T>, assertion)` — runs a property test against an interaction target with a generated value
- `Property.ForAll<TState>(IInteractionTarget, InteractionStateMachine<TState>)` — runs a full state-machine property test against an interaction target

---

## [0.18.0] — 2026-04-23

### Added

**Time** (`Conjecture.Time`)
- `Generate.IanaZoneIds(bool preferDst = false)` — generates IANA time zone ID strings, with optional DST-aware bias
- `Generate.WindowsZoneIds()` — generates Windows registry time zone ID strings
- `Generate.TimeZone(bool preferDst = false)` — generates `TimeZoneInfo` instances (unified replacement for the separate IANA/Windows overloads)
- `Generate.AdvancingClocks(TimeSpan maxJump)` — generates `FakeTimeProvider` instances whose clock advances monotonically on each read
- `Generate.ClockWithAdvances(int advanceCount, TimeSpan maxJump, bool allowBackward = false)` — generates a `FakeTimeProvider` paired with its list of time advances
- `Generate.RecurringEvents(Func<DateTimeOffset, DateTimeOffset?> nextOccurrence, TimeZoneInfo zone, TimeSpan window)` — generates `RecurringEventSample` values: a DST-aware window of event occurrences for testing scheduling logic
- `RecurringEventSample` — record holding `WindowStart`, `WindowEnd`, `Occurrences`, `Zone`, and `NextOccurrence` for a recurring event sample
- `.NearDstTransition()` on `Strategy<RecurringEventSample>` — biases the recurring event window toward DST transition boundaries
- `Strategy<DateTimeOffset>.WithPrecision(TimeSpan precision)` — truncates generated offsets to the given precision
- `Strategy<DateTimeOffset>.WithStrippedOffset()` — returns both the original and a zero-UTC-offset copy as a named tuple
- `Strategy<DateTime>.WithKinds()` — annotates each generated `DateTime` with its `DateTimeKind` as a named tuple
- `Strategy<DateOnly>.NearMonthBoundary()` — biases generated dates toward the first and last days of months
- `Strategy<DateOnly>.NearLeapDay()` — biases generated dates toward February 29 on leap years
- `Strategy<TimeOnly>.NearMidnight()` / `.NearNoon()` / `.NearEndOfDay()` — bias time-of-day generation toward common boundary values

---

## [0.17.0] — 2026-04-23

### Added

**Money** (`Conjecture.Money`) — new package
- `Generate.Decimal(decimal min, decimal max, int? scale = null)` — scaled decimal generation within a range; defaults to 6 decimal places when scale is omitted
- `Generate.Iso4217Codes()` — samples uniformly from all 141 active ISO 4217 alphabetic currency codes (embedded snapshot; excludes withdrawn codes)
- `Generate.Amounts(string currencyCode, decimal min = 0m, decimal max = 10_000m)` — generates decimal amounts scaled to the currency's ISO 4217 minor-unit decimal places (0 for JPY, 2 for USD, 3 for BHD); throws `ArgumentException` for unknown codes
- `Generate.RoundingModes()` — samples uniformly from all `System.MidpointRounding` enum values

---

## [0.16.0] — 2026-04-22

### Added

**Core** (`Conjecture.Core`)
- `Generate.OneOf<T>(params ReadOnlySpan<Strategy<T>> strategies)` — span overload that avoids heap-array allocation at inline call sites (`Generate.OneOf(a, b, c)`). The array overload is retained for ABI compatibility and collection-passed call sites.

### Changed

**Time** (`Conjecture.Time`)
- `TimeGenerate.TimeZones()` and `TimeGenerate.ClockSet(...)` are now exposed as `Generate.TimeZones()` and `Generate.ClockSet(...)` via a C# 14 `extension(Generate)` block on `TimeGenerateExtensions`. A single `using Conjecture.Time;` is enough — no separate `TimeGenerate` class needed. The `TimeGenerate` static class has been removed (breaking change, pre-1.0).

---

## [0.15.0] — 2026-04-22

### Added

**Regex** (`Conjecture.Regex`)
- `Generate.ReDoSHunter(string pattern, int maxMatchMs = 5)` — adversarial string generation that targets catastrophic backtracking; biases repetition draws toward maximum counts and appends a non-matching suffix to force anchor failure
- `Generate.ReDoSHunter(Regex regex, int maxMatchMs = 5)` — same, accepting a pre-compiled `Regex` instance; `RegexOptions.NonBacktracking` falls back to `Generate.Matching` with diagnostic label `"redos:non-backtracking"`

---

## [0.14.0] — 2026-04-21

### Added

**Core** (`Conjecture.Core`)
- `Generate.For<T>()` / `Generate.For<T>(configure)` — automatic data generation for arbitrary types, with optional per-property strategy overrides via `ForConfiguration<T>`
- `ForConfiguration<T>` — fluent builder for overriding individual property strategies and reading them back by name
- `GenForRegistry` — low-level registry for custom type factories and per-property overrides (`Register`, `RegisterOverride`, `ResolveWithOverrides`)
- `Generate.Guids()` — generates random `Guid` values
- `Generate.Decimals()` / `Generate.Decimals(min, max)` — generates `decimal` values
- `Generate.DateTimes()` / `Generate.DateTimes(min, max)` — generates `DateTime` values
- `Generate.Chars()` — generates random `char` values
- `[GenRange]` attribute — annotate numeric properties with a `[min, max]` range hint for automatic generation
- `[GenStringLength]` attribute — annotate string properties with `minLength`/`maxLength` hints
- `[GenRegex]` attribute — annotate string properties with a regex pattern hint
- `[GenMaxDepth]` attribute — annotate recursive types with a max recursion depth hint

### Changed

**Regex** (`Conjecture.Regex`)
- `Matching`, `NotMatching`, `Email`, `NotEmail`, `Url`, `NotUrl`, `Uuid`, `NotUuid`, `IsoDate`, `NotIsoDate`, `CreditCard`, `NotCreditCard` now surface on `Generate.*` via a C# 14 `extension(Generate)` block on `Conjecture.Core.RegexGenerateExtensions`. A single `using Conjecture.Core;` is enough to see them — no `using Conjecture.Regex;` required. The `RegexGenerate` static factory has been removed (pre-release, no forwarder)
- `KnownRegex` — static class exposing compiled `Regex` instances for common patterns (`Email`, `Url`, `Uuid`, `IsoDate`, `CreditCard`)
- `RegexGenOptions` / `UnicodeCoverage` — options type for controlling Unicode coverage (`Ascii` vs `Full`) in regex-based generators

---

## [0.13.0] — 2026-04-19

### Added

**TestingPlatform** (`Conjecture.TestingPlatform`)
- `ConjectureTestingPlatformExtensions` — extension class for integrating Conjecture with Microsoft Testing Platform (MTP)
- `RegisterConjectureFramework` extension on `ITestApplicationBuilder` — registers the Conjecture test framework with MTP in one call
- `AddExtensions` helper — wires up MTP extensions from command-line args

---

## [0.12.0] — 2026-04-19

### Added

**Core** (`Conjecture.Core`)
- `SelectManyDirectStrategy<TSource, TResult>` — internal zero-alloc `SelectMany` path; accepts `Func<TSource, ConjectureData, TResult>` directly, eliminating the per-`Generate` wrapper allocation (~32 B/call saving)
- Internal `StrategyExtensions.SelectMany` overload routing to `SelectManyDirectStrategy` for hot-path composition

### Changed

**Core** (`Conjecture.Core`)
- `RecursiveStrategy<T>` pre-builds the full depth-level array at construction time, eliminating per-`Generate` `DepthLimitedStrategy` heap allocations
- `WhereStrategy` now rolls back rejected IR nodes (`data.TruncateNodes`) to prevent unbounded node accumulation on filtered-out values

---

## [0.11.0] — 2026-04-18

### Added

**FSharp** (new package `Conjecture.FSharp`)
- `Gen<'a>` type — F#-native generator wrapping `Strategy<T>`
- `Gen` module with primitives: `int`, `bool`, `float`, `string`, `guid`, `byte`, `char`; combinators: `list`, `option`, `result`, `set`, `seq`, `tuple2`
- `Gen.auto<'a>` — automatic generator derivation via `FSharp.Reflection` for records, discriminated unions, and tuples
- `gen { }` computation expression (`GenBuilder`) for monadic generator composition
- `PropertyRunner` — runs property tests from F# using `ConjectureSettings`
- `FSharpFormatter` — pretty-printer for F# union and record values in failure output

**FSharp.Expecto** (new package `Conjecture.FSharp.Expecto`)
- `property` combinator — integrates Conjecture property tests with the Expecto test framework

**Generators** (`Conjecture.Generators`)
- `HierarchyTypeModel` and `HierarchyTypeModelExtractor` — model for sealed class hierarchies
- `HierarchyStrategyEmitter` — emits `Generate.OneOf(…)` strategies for abstract base types with sealed concrete subtypes
- Hierarchy pipeline wired into `ArbitraryGenerator` for auto-generation of sealed hierarchies

**Analyzers** (`Conjecture.Analyzers`)
- CON205 — warns when a concrete subtype of a sealed hierarchy is missing an `[Arbitrary]` attribute

**MCP** (`Conjecture.Mcp`)
- `suggest-strategy-for-sealed-hierarchy` tool — suggests generation strategies for sealed class hierarchies

---

## [0.10.0] — 2026-04-17

### Added

**Core** (`Conjecture.Core`)
- `ConjectureObservability` — static `ActivitySource` and `Meter` singletons (name `"Conjecture.Core"`) for OpenTelemetry trace and metrics integration; zero overhead when no listener is attached
- `PartialConstructorContext` — context carrier for partial constructor generation; exposes `Current` and `Use()` for strategy emitters
- `ConjectureSettings.TestName` — optional test method name; populated by framework adapters to tag the `test.name` attribute on the `PropertyTest` trace span
- `ConjectureSettings.TestClassName` — optional test class name; populated by framework adapters to tag the `test.class.name` attribute on the `PropertyTest` trace span
- OTel Activity spans in `TestRunner`: `PropertyTest` (root), `PropertyTest.Generation`, `PropertyTest.Shrinking`, `PropertyTest.Targeting` — each with relevant tags (seed, examples, reductions, labels, etc.)
- OTel metrics instruments: `conjecture.property.examples_total`, `conjecture.property.failures_total`, `conjecture.property.duration_seconds`, `conjecture.generation.rejections_total`, `conjecture.shrink.passes_total`, `conjecture.shrink.reductions_total`, `conjecture.targeting.best_score`, `conjecture.database.replays_total`, `conjecture.database.saves_total`

**LinqPad** (`Conjecture.LinqPad`)
- `StrategyCustomMemberProvider<T>` — LINQPad custom member provider for `Strategy<T>`; surfaces generated sample values in the LINQPad results panel
- `StrategyLinqPadExtensions.ShrinkTraceHtml<T>` — extension that renders a shrink trace as an HTML object for LINQPad output

---

## [0.9.0] — 2026-04-15

### Added

**TestingPlatform** (new package `Conjecture.TestingPlatform`)
- Native Microsoft Testing Platform adapter — test project runs as a self-contained executable (`OutputType=Exe`), no framework runner required
- `[Property]` attribute with full settings surface: `MaxExamples`, `Seed`, `UseDatabase`, `MaxStrategyRejections`, `DeadlineMs`, `Targeting`, `TargetingProportion`, `ExportReproOnFailure`, `ReproOutputPath`
- CLI options `--conjecture-seed` and `--conjecture-max-examples` to override settings globally at run time
- `ITrxReportCapability` support for TRX report generation via `dotnet test --report-trx`

### Changed

- `Conjecture.Interactive`: all output switched from HTML/SVG to plain text
- `SvgHistogram` renamed to `TextHistogram`
- `ShrinkTraceResult<T>.Html` renamed to `.Text`

### Removed

- `ConjectureKernelExtension` — Polyglot Notebooks auto-load (`Microsoft.DotNet.Interactive` deprecated)
- `Microsoft.DotNet.Interactive` dependency removed from `Conjecture.Interactive`

---

## [0.8.0] — 2026-04-14

### Added

**Analyzers** (new package `Conjecture.Analyzers`, bundled into `Conjecture.Core.nupkg`)
- CON107: Non-deterministic operation inside `[Property]` (`Guid.NewGuid()`, `DateTime.Now`, `Random`, etc.)
- CON108: `Assume.That` condition always true given built-in strategy constraint (`PositiveInts`, `NegativeInts`, `NonNegativeInts`)
- CON109: Missing strategy for `[Property]` parameter type
- CON110: Async `[Property]` method contains no `await`
- CON111: `Target.Maximize`/`Target.Minimize` outside `[Property]` method
- CJ0050: Suggest named extension property (`.Positive`, `.NonEmpty`) instead of equivalent `.Where()` — with code fix

**Time** (new package `Conjecture.Time`)
- `TimeGenerate.TimeZones()` — strategy over system time zones, shrinks toward UTC
- `TimeGenerate.ClockSet(nodeCount, maxSkew)` — generates an array of `FakeTimeProvider` instances with clock skew
- `TimeProviderArbitrary` — `[Arbitrary]` auto-provider for `TimeProvider` parameters
- `DateTimeOffsetExtensions`: `.NearMidnight()`, `.NearLeapYear()`, `.NearEpoch()`, `.NearDstTransition(zone?)`

**Interactive** (new package `Conjecture.Interactive`)
- `Strategy<T>.Preview(count, seed)` — quick-look HTML table of sample values
- `Strategy<T>.SampleTable(count, seed)` — indexed HTML sample table
- `Strategy<T>.Histogram(sampleSize, bucketCount, seed)` — SVG histogram of distribution
- `Strategy<T>.ShrinkTrace(seed, failingProperty)` — step-by-step shrink trace
- `ConjectureKernelExtension` — Polyglot Notebooks auto-load

**Core**
- `IPropertyTest` and `IReproductionExport` interfaces for framework-agnostic attribute introspection
- `ConjectureSettings.From(IPropertyTest, ILogger?)` factory for constructing settings from attribute data
- `ConjectureStrategyRegistrar` for plugging in custom strategy resolution
- `Generate.FromBytes<T>(ReadOnlySpan<byte>)` — deterministic replay from a fixed byte buffer
- `Generate.DateTimeOffsets()` / `Generate.DateTimeOffsets(min, max)`
- `Generate.TimeSpans()` / `Generate.TimeSpans(min, max)`
- `Generate.DateOnlyValues()` / `Generate.DateOnlyValues(min, max)`
- `Generate.TimeOnlyValues()` / `Generate.TimeOnlyValues(min, max)`

**Tool**
- `PlanRunner` resolves `IStrategyProvider<T>` via reflection for arbitrary types in plan steps

---

## [0.7.0] — 2026-04-11

### Added

**Core**
- `DataGen` static class with `Sample<T>`, `SampleOne<T>`, and `Stream<T>` for generating data outside of property tests
- `IOutputFormatter` interface with `Name` and `WriteAsync<T>` for pluggable output serialisation
- `ConjectureSettings.ExportReproOnFailure` and `ReproOutputPath` for saving reproduction scripts on failure
- `StrategyExtensionProperties` extension properties on `Strategy<int>`, `Strategy<string>`, and `Strategy<List<T>>`: `.Positive`, `.Negative`, `.NonZero`, `.NonEmpty`
- `|` operator on `Strategy<T>` via `StrategyExtensionProperties` for strategy union
- `Generate.Identifiers(...)`, `Generate.NumericStrings(...)`, `Generate.VersionStrings(...)` string generators

**Formatters** (new package `Conjecture.Formatters`)
- `JsonOutputFormatter` — serialises generated data as a JSON array
- `JsonLinesOutputFormatter` — serialises generated data as newline-delimited JSON

**Tool** (new package `Conjecture.Tool`)
- `AssemblyLoader` — discovers `IStrategyProvider` types in an assembly
- `GenerateCommand.ExecuteAsync(...)` — CLI entry point for ad-hoc data generation
- `Plan` sub-namespace: `GenerationPlan`, `PlanStep`, `OutputConfig`, `PlanRunner`, `PlanResult`, `RefExpression`, `RefResolver`, `PlanException` for YAML-driven multi-step generation plans

**Xunit**
- `PropertyAttribute.ExportReproOnFailure` and `ReproOutputPath` for per-test repro export configuration

---

## [0.6.0-alpha.1] — 2026-04-05

First public alpha release. All seven implementation phases are complete.

### Added

**Core engine**
- `ConjectureData` byte-stream-backed test case generation
- `Strategy<T>` abstract base with `Draw(ConjectureData)` semantics
- `SplittableRandom` (SplitMix64) reproducible PRNG
- `Assume.That(condition)` for filtering
- `[Property]` attribute with auto-resolved parameter strategies

**Strategy library**
- Primitives: `Generate.Booleans()`, `Generate.Bytes(size)`, `Generate.Integers<T>()`, `Generate.Doubles()`, `Generate.Floats()`
- Strings: `Generate.Strings(...)`, `Generate.Text(...)`
- Collections: `Generate.Lists<T>()`, `Generate.Sets<T>()`, `Generate.Dictionaries<K,V>()`
- Combinators: `Select`, `Where`, `SelectMany`, `Zip`, `OrNull`, `WithLabel`
- Choice: `Generate.Just()`, `Generate.OneOf()`, `Generate.SampledFrom()`, `Generate.Enums<T>()`
- Composition: `Generate.Compose(ctx => ...)` imperative builder
- Recursive: `Generate.Recursive<T>(baseCase, recursive, maxDepth)`
- Stateful: `Generate.StateMachine<TMachine, TState, TCommand>(maxSteps)`

**Shrinking**
- 10-pass byte-stream shrinking (ZeroBlocks, DeleteBlocks, LexMinimize, IntegerReduction, FloatSimplification, StringAware, BlockSwapping, CommandSequence, and more)
- No custom shrinker code required — works universally for all types

**Targeted testing**
- `Target.Maximize(score, label)` / `Target.Minimize(score, label)`
- `IGeneratorContext.Target(score, label)` inside `Generate.Compose`
- Hill-climbing phase after random generation

**Stateful testing**
- `IStateMachine<TState, TCommand>` interface
- Command sequence generation and shrinking
- `StateMachineRun<TState>` result with step-by-step failure reporting

**Test framework adapters**
- `Conjecture.Xunit` — xUnit v2
- `Conjecture.Xunit.V3` — xUnit v3
- `Conjecture.NUnit` — NUnit 4
- `Conjecture.MSTest` — MSTest

**Parameter resolution attributes**
- `[From<TProvider>]` — custom `IStrategyProvider<T>`
- `[FromFactory(methodName)]` — static factory method
- `[Example(args)]` — explicit test cases run before generated ones
- `[Arbitrary]` — source generator marker

**Roslyn tooling** (bundled in `Conjecture.Core`)
- Source generator: auto-derives `IStrategyProvider<T>` for `[Arbitrary]` types
- 6 analyzers: CON100–CON105
- Code fixes for common diagnostics

**Example database**
- SQLite-backed persistence of failing byte buffers
- Automatic replay on subsequent runs for regression prevention

**Structured logging**
- `ILogger` integration via `ConjectureSettings.Logger`
- Auto-wired to framework output in all four adapters
- 12 structured log events covering generation, shrinking, and targeting

**Release infrastructure**
- MinVer tag-based versioning
- SourceLink + deterministic builds
- GitHub Actions release workflow (`v*` tag → NuGet publish)
- Public API tracking (`PublicAPI.Shipped.txt`)

[0.9.0]: https://github.com/kommundsen/Conjecture/releases/tag/v0.9.0
[0.8.0]: https://github.com/kommundsen/Conjecture/releases/tag/v0.8.0
[0.7.0]: https://github.com/kommundsen/Conjecture/releases/tag/v0.7.0
[0.6.0-alpha.1]: https://github.com/kommundsen/Conjecture/releases/tag/v0.6.0-alpha.1
