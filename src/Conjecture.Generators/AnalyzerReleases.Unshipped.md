### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
CON203 | Conjecture | Error | Multiple partial constructors declared on [Arbitrary] type
CON204 | Conjecture | Error | Primary constructor combined with partial constructor on [Arbitrary] type
CON205 | Conjecture | Warning | Concrete subtype excluded from sealed hierarchy strategy; lacks [Arbitrary] attribute
CON206 | Conjecture | Error | [StrategyRegex] used without a reference to the package Conjecture.Regex
CON300 | Conjecture | Error | [Arbitrary] base type must be abstract
CON301 | Conjecture | Error | [Arbitrary] base type must be a class or record, not an interface or struct
CON302 | Conjecture | Error | No concrete [Arbitrary] subtypes found for abstract base type
CON310 | Usage | Error | Strategy.For<T>() target is an interface
CON311 | Usage | Error | Strategy.For<T>() target is abstract with no [Arbitrary] subtypes
CON312 | Usage | Error | Strategy.For<T>() has no registered provider
CON313 | Usage | Warning | Mutually recursive [Arbitrary] types without [StrategyMaxDepth]