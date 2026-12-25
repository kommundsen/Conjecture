# 0067. Focus on four packages

**Date:** 2026-12-25
**Status:** Accepted

## Context

Conjecture had grown to 35 packages around one engine. Most of the upkeep came from the packages around it: dependency updates, vulnerable transitive packages, and six test framework adapters. Meanwhile bugs in the engine's own adapters went unnoticed, such as properties that returned `false` and still passed.

The wide list also made Conjecture hard to discover. A new user had to choose between dozens of packages before writing a first property, and several packages held only a few types.

## Decision

Keep four packages: Core, Xunit.V3, MSTest and NUnit.

Merge eight into Core, so that one package holds everything a property needs: Regex, Time, Core.Abstractions, Testing.Abstractions, Interactions, Interactions.Abstractions, Interactive, and scaled decimals and rounding modes from Money.

Retire the other 23:

- Aspire, Aspire.Abstractions, Aspire.EFCore, Aspire.Http
- AspNetCore, EFCore, AspNetCore.EFCore
- Http, Grpc, Messaging, Messaging.AzureServiceBus, Messaging.RabbitMq
- JsonSchema, JsonSchema.Abstractions, OpenApi, Protobuf
- Xunit (v2), TestingPlatform
- FSharp, FSharp.Expecto
- Mcp, LinqPad, Formatters

The unpublished command line tool, Conjecture.Tool, goes too.

A package stays when it is the engine or an adapter for a test framework that is actively developed.

Strategies that create clocks take a function that creates one from its start, so that Core doesn't depend on `Microsoft.Extensions.TimeProvider.Testing`. That works with any clock type, and `TimeProvider` parameters no longer get a value by themselves.

## Consequences

- Fewer dependencies to update, and a shorter build and test run.
- Users of a retired package stay on 0.30.0 or copy the code. Published versions keep working, and the code stays available at tag `v0.30.0`.
- Users of xUnit v2 must move to v3 to get new versions.
- Core gets larger, but installing it is enough for everything except the test framework.
- With no satellite packages left, the split between `Conjecture.{Pkg}` and `Conjecture.{Pkg}.Abstractions` is no longer needed.
- EFCore and AspNetCore are the first candidates to come back after 1.0.

## Alternatives Considered

- **Keep everything, and only fix bugs.** The upkeep would keep taking the time the engine needs.
- **Move the retired packages to a second repository.** It would hide the upkeep rather than remove it.
- **Keep Regex and Time as their own packages.** Regex has no dependencies, and Time only needed one for `FakeTimeProvider`, so the split mostly hid their strategies.
- **One package for everything.** Every user would get the dependencies of all three test frameworks.
