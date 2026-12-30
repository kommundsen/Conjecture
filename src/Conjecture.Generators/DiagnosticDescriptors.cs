// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;

namespace Conjecture.Generators;

internal static class DiagnosticDescriptors
{
    private const string NoStrategy = "There is no strategy for '{0}', because {1}. To generate it anyway, write an IStrategyProvider<T> with [DefaultStrategy].";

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
        messageFormat: "Member '{0}' has unsupported type '{1}', so no strategy is generated. Add [GenerateStrategy] to that type too. Or remove it from this type, because a type that a test uses doesn't need it.",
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
        title: "Interface has no strategy",
        messageFormat: NoStrategy,
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con311 = new(
        id: "CON311",
        title: "Abstract type has no strategy",
        messageFormat: NoStrategy,
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con312 = new(
        id: "CON312",
        title: "Type has no strategy",
        messageFormat: NoStrategy,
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

    internal static readonly DiagnosticDescriptor Con314 = new(
        id: "CON314",
        title: "[DefaultStrategy] can't be used",
        messageFormat: "[DefaultStrategy] on '{0}' has no effect, because {1}",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor Con315 = new(
        id: "CON315",
        title: "Closed type with subtypes that are never generated",
        messageFormat: "The strategy for the closed type '{0}' leaves out subclasses that this project can't see: {1}. Make them {2}.",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}