# Versions and compatibility

From version 1.0, Conjecture follows [Semantic Versioning](https://semver.org/). In a version such as 1.4.2, 1 is the major, 4 the minor and 2 the patch version. This page says what an update can change.

| Update | What it can bring |
|---|---|
| Patch, such as 1.4.2 to 1.4.3 | Bug fixes |
| Minor, such as 1.4 to 1.5 | New features, other examples for your tests, and more checks in features that look for bugs |
| Major, such as 1.x to 2.0 | Breaking changes |

The [changelog](../changelog.md) lists the changes of each version. The four packages always have the same version number, so update them together. The packages for test frameworks need exactly the same version of `Conjecture.Core`, and [NuGet warns or stops the build](../how-to/troubleshoot.md#the-build-shows-nu1107-nu1605-or-nu1608) if they get another one.

## What stays the same until 2.0

- Your code compiles and runs. This covers all public types and members of the four packages. Something that will go away is marked `[Obsolete]` in a minor version first, and removed in the next major version.
- Default settings, such as 100 examples for each test.
- What a strategy can generate: the limits you give always hold. Without limits, a strategy gets no new kinds of values, such as when strings began to include emoji in 0.37.0.
- What you need: 1.x works with .NET 10 and .NET 11, and with version 4.x of `xunit.v3`, NUnit 4 and 5, and MSTest 4. A minor version can need a newer minor version of the test framework.

## What can change in any version

- Which examples your tests get, and so also what a [seed](#seeds) gives. Conjecture may try some values more often than before.
- Which example a failure shrinks to
- Texts, such as failure messages, the summary, logs and exported files. Don't compare them in tests or parse them.
- Names in the telemetry. The changelog then says so.
- Files of [saved examples](#saved-examples)

In a minor version also:

- What Conjecture tries or checks for you: new kinds of damage in `Strategy.DamagedFiles`, new faults in `Property.ForAllFaults`, and new rules in `Property.ForAllInterfaceRules`. A test that passed can then fail. The changelog lists each one. To leave out a rule or a kind of fault, use `except` or `FaultOptions.Kinds`.
- Analyzer rules: new ones are infos or warnings, which can fail a build that treats warnings as errors. A new rule is only an error if the test couldn't work anyway.
- Members of `IGenerationContext`: Conjecture implements this interface, so code that uses it isn't affected. The interfaces that you implement, such as `IStrategyProvider<T>` and `IStateMachine<TState, TCommand>`, get no new members that you'd have to add.

The namespace `Conjecture.Generated` is only for the code that the source generator writes. Don't call it yourself. An assembly that was built with an earlier 1.x keeps working.

A new version can also find a bug in your code that earlier ones missed. That isn't a breaking change.

## Seeds

Use a seed to repeat a failure that you are working on, not to keep it for later. It gives the same examples as long as all of these stay the same:

- The version of Conjecture
- The parameters of the test and their strategies
- The [constants and calls](strategies.md#constants-from-your-code) in the code under test
- The version of .NET and, for time zones and cultures, the operating system

Any version of Conjecture can change what a seed gives, even a patch. The changelog says when one does. The same is true for data made with `WithSeed`.

To keep an input for good, write it as an [`[Example]`](attributes.md#example). Your test then gets exactly these values, whatever the version. To keep generated data, save it to a file.

## Saved examples

The [saved example](../explanation/example-database.md) of a failing test has the choices behind the values, not the values themselves. After an update, the same choices can stand for another value, or for none. Conjecture then deletes or ignores the file, and has to find the failure again. Nothing else breaks, and your tests still run all their new examples.

So fix a failure, or write it as an `[Example]`, before you update Conjecture.

## Before 1.0

Versions 0.x could break anything in any minor version. The changelog says how to update.

Version 0.31.0 went from many packages to four. The published versions of the others keep working, and their code is at the tag [`v0.30.0`](https://github.com/kommundsen/Conjecture/tree/v0.30.0). [Decision 0067](https://github.com/kommundsen/Conjecture/blob/main/docs/decisions/0067-focus-on-four-packages.md) says which ones and why.

## Support

Only the newest version gets fixes, also for [security problems](https://github.com/kommundsen/Conjecture/security/policy).
