; Shipped analyzer releases

## Release 0.6.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON200 | Conjecture | Error | No accessible constructor; cannot emit strategy
CON201 | Conjecture | Error | Type is not partial
CON202 | Conjecture | Warning | Unsupported member type; cannot auto-generate strategy

## Release 0.32.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON203 | Conjecture | Error | Multiple partial constructors declared on [GenerateStrategy] type
CON204 | Conjecture | Error | Primary constructor combined with partial constructor on [GenerateStrategy] type
CON205 | Conjecture | Warning | Concrete subtype excluded from sealed hierarchy strategy; lacks [GenerateStrategy] attribute
CON300 | Conjecture | Error | [GenerateStrategy] base type must be abstract
CON301 | Conjecture | Error | [GenerateStrategy] base type must be a class or record, not an interface or struct
CON302 | Conjecture | Error | No concrete [GenerateStrategy] subtypes found for abstract base type
CON310 | Usage | Error | Strategy.For<T>() target is an interface
CON311 | Usage | Error | Strategy.For<T>() target is abstract with no [GenerateStrategy] subtypes
CON312 | Usage | Error | Strategy.For<T>() has no registered provider
CON313 | Usage | Warning | Mutually recursive [GenerateStrategy] types without [StrategyMaxDepth]

## Release 0.43.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON314 | Usage | Error | [DefaultStrategy] on a class that can't be a default

## Release 0.47.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON315 | Usage | Warning | A closed type with subtypes that the project can't see
