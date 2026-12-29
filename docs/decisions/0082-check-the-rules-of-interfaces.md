# 0082. Check the rules of interfaces

**Date:** 2026-12-29
**Status:** Accepted

## Context

An interface such as `IEquatable<T>` has rules that the compiler can't check: equal values have equal hash codes, an order has no cycles, `TryParse` never throws. Each project can write these properties itself, but few do, and it is easy to forget one, such as `null` or an object of another type. Two random values are also almost never equal, so a simple test of the hash codes passes without testing them.

.NET keeps the type argument at run time and has static members in interfaces, so a library can find out by itself what a type implements.

## Decision

Add `Property.ForAllInterfaceRules(strategy, except)` to Core.

- **One call checks everything that the type implements.** A type without any of the interfaces throws, so that the test doesn't pass without checking anything.
- **The strategy makes one value.** Conjecture makes the others from the same recorded choices: the same again, with letters in the other case, with one choice changed, or new. A comparison that ignores the case, or a member that forgets a property, is hard to find otherwise.
- **`except` names the rules to leave out.** Some types break one on purpose, most often `OrderMatchesEquality`. The message says which name to use.
- **The broken rule is the place of the failure,** so two broken rules in one run are [two failures](0076-report-several-bugs-from-one-run.md).
- **The message shows the calls with their answers,** because the exception itself comes from Conjecture.
- **Rules that types of .NET break are weaker.** Values with NaN aren't compared, and parsing must give the same text, not the same value, because `DateTime` writes no fractions.

## Consequences

- A type whose `Equals` the compiler writes, such as a record, rarely fails. The docs recommend the check for handwritten code.
- A type that can't compare all its values, such as amounts in different currencies, needs a strategy for values that it can compare.
- The operators are found with reflection, so the method isn't safe for trimming or Native AOT.
- A new interface with rules can become a new `InterfaceRules` value. Tests that passed may then fail.
- A strategy that gives another value from the same choices, such as one with a counter, never gives equal values.

## Alternatives Considered

- **One method for each interface.** The user has to know which ones the type implements, and forgets the next one.
- **Only a recipe in the docs.** The text would be about 100 lines of code, and most of the mistakes are in the parts that people leave out.
- **`IEqualityComparer<T>` and `IComparer<T>`.** They have the same rules, but are separate objects that the user would have to pass. It can be added later.
- **A list of allowed exceptions for `CompareTo`.** Every rule about order would then have gaps. A narrower strategy says it better.
