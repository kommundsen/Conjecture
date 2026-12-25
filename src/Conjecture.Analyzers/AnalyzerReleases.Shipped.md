; Shipped analyzer releases

## Release 0.6.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON100 | Conjecture | Warning | Assertion used inside a void [PropertyTest] method
CON101 | Conjecture | Warning | High-rejection .Where() predicate
CON102 | Conjecture | Info | Sync-over-async inside a [PropertyTest] method
CON103 | Conjecture | Error | Strategy bounds are inverted; min > max
CON104 | Conjecture | Warning | Property.Assume(false) always skips the example
CON105 | Conjecture | Info | [GenerateStrategy] provider exists but [From<T>] not used
