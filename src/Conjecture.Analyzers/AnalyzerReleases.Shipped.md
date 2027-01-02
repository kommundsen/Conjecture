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

## Release 0.33.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON112 | Conjecture | Error | Property.ForAll is not awaited
CON113 | Conjecture | Info | Suggest named method (was CJ0050)

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CJ0050 | Usage | Info | Renamed to CON113
CON100 | Conjecture | Warning | Assertions are the normal style for a property

## Release 0.37.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON114 | Conjecture | Error | MSTest can't run this property

## Release 0.38.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON115 | Conjecture | Error | Parameter has no strategy of its type
CON116 | Conjecture | Error | [Example] doesn't fit the parameters

## Release 0.39.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON117 | Conjecture | Error | [StrategyRange] doesn't fit the type
CON118 | Conjecture | Warning | Sample() or Stream() inside a property

## Release 0.41.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON119 | Conjecture | Warning | Setting that ForAllSizes ignores

## Release 0.42.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON120 | Conjecture | Error | [StrategySize] or [StrategyStringLength] can't work

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON119 | Conjecture | Warning | GrowthOptions only has settings that ForAllSizes uses

## Release 0.43.0

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON105 | Conjecture | Info | A type with [GenerateStrategy] works without [From<T>]

## Release 1.2.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON121 | Conjecture | Warning | A method passes its IGenerationContext on to itself
