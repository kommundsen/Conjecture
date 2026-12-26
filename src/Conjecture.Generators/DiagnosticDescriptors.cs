// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;

namespace Conjecture.Generators;

internal static class DiagnosticDescriptors
{
    internal static readonly DiagnosticDescriptor Con200 = new(
        id: "CON200",
        title: "No accessible constructor",
        messageFormat: "Type '{0}' has no accessible constructor; cannot emit strategy",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con201 = new(
        id: "CON201",
        title: "Type is not partial",
        messageFormat: "Type '{0}' decorated with [GenerateStrategy] must be partial",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con202 = new(
        id: "CON202",
        title: "Unsupported member type",
        messageFormat: "Member '{0}' has unsupported type '{1}', so no strategy is generated. Add [GenerateStrategy] to that type, or write an IStrategyProvider<T> yourself.",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con203 = new(
        id: "CON203",
        title: "Multiple partial constructors",
        messageFormat: "[GenerateStrategy] type declares more than one partial constructor",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con204 = new(
        id: "CON204",
        title: "Primary constructor combined with partial constructor",
        messageFormat: "[GenerateStrategy] type combines a primary constructor with a partial constructor declaration; use the standard path without a partial constructor",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con205 = new(
        id: "CON205",
        title: "Concrete subtype excluded from sealed hierarchy strategy",
        messageFormat: "'{0}' is a concrete subtype of '{1}' but lacks [GenerateStrategy]; it will not be included in the generated OneOf strategy. Add [GenerateStrategy] to include it.",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con300 = new(
        id: "CON300",
        title: "Base type must be abstract",
        messageFormat: "Type '{0}' must be abstract",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con301 = new(
        id: "CON301",
        title: "Base type must be a class or record",
        messageFormat: "Type '{0}' must be a class or record, not {1}",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con302 = new(
        id: "CON302",
        title: "No concrete subtypes found",
        messageFormat: "No concrete subtypes found for abstract type '{0}'",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con310 = new(
        id: "CON310",
        title: "Strategy.For<T>() target is an interface",
        messageFormat: "Strategy.For<{0}>() cannot generate a strategy because '{0}' is an interface; apply [GenerateStrategy] to each concrete implementation and compose with Strategy.OneOf()",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con311 = new(
        id: "CON311",
        title: "Strategy.For<T>() target is abstract with no [GenerateStrategy] subtypes",
        messageFormat: "Strategy.For<{0}>() cannot generate a strategy because '{0}' is abstract and has no [GenerateStrategy]-decorated concrete subtypes",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con312 = new(
        id: "CON312",
        title: "Strategy.For<T>() has no registered provider",
        messageFormat: "Strategy.For<{0}>() cannot generate a strategy because no IStrategyProvider<{0}> is registered; add [GenerateStrategy] to '{0}', or to the types it is made of",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con313MutualRecursionWithoutMaxDepth = new(
        id: "CON313",
        title: "Mutual recursion without [StrategyMaxDepth]",
        messageFormat: "Types '{0}' and '{1}' are mutually recursive but neither has [StrategyMaxDepth]. Add [StrategyMaxDepth(n)] to cap generation depth.",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}