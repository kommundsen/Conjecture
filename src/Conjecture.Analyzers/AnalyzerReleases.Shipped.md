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

## Release 0.32.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON107 | Conjecture | Warning | Non-deterministic operation inside a [PropertyTest] method
CON108 | Conjecture | Warning | Property.Assume condition always true given strategy constraint
CON109 | Conjecture | Warning | CON109Analyzer
CON110 | Conjecture | Info | CON110Analyzer
CON111 | Conjecture | Warning | CON111Analyzer
CJ0050 | Usage | Info | Suggest named method
