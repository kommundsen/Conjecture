// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Conjecture.Generators;

/// <summary>Incremental source generator that emits <c>{TypeName}StrategyProvider</c> implementations for types decorated with <c>[GenerateStrategy]</c>.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class StrategyProviderGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var types = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "Conjecture.GenerateStrategyAttribute",
                predicate: static (node, _) => node is TypeDeclarationSyntax,
                transform: static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol);

        var registry =
            context.CompilationProvider.Select(static (compilation, _) => ProviderRegistry.Build(compilation));

        // Concrete pipeline: filter out abstract types
        var concreteTypes = types
            .Where(static symbol => !symbol.IsAbstract && !BuiltInTypes.IsUnion(symbol));

        IncrementalValuesProvider<(INamedTypeSymbol Symbol, ImmutableDictionary<string, string> Registry)> concreteCombined =
            concreteTypes.Combine(registry);

        context.RegisterSourceOutput(concreteCombined, static (ctx, item) =>
        {
            (var symbol, var reg) = item;
            (var model, var diagnostics) = TypeModelExtractor.Extract(symbol, reg);

            var hasError = false;
            foreach (var d in diagnostics)
            {
                ctx.ReportDiagnostic(d);
                if (d.Severity == DiagnosticSeverity.Error)
                {
                    hasError = true;
                }
            }

            if (hasError || model!.HasUnsupportedMember)
            {
                return;
            }

            var source = StrategyEmitter.Emit(model);
            var hintName = model.IsPartial ? model.TypeName + ".g" : model.TypeName + "StrategyProvider.g";
            ctx.AddSource(hintName, source);
        });

        // Hierarchy pipeline: only abstract types
        var abstractTypes = types
            .Where(static symbol => symbol.IsAbstract);

        var markedSymbols = types.Collect();

        var compilationProvider = context.CompilationProvider;

        var hierarchyCombined = abstractTypes.Combine(markedSymbols).Combine(compilationProvider.Combine(registry));

        context.RegisterSourceOutput(hierarchyCombined, static (ctx, item) =>
        {
            ((var baseSymbol, var allSymbols), (var compilation, var reg)) = item;
            var usableSymbols = allSymbols.Where(symbol => TypeModelExtractor.CanGenerate(symbol, reg));
            (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, usableSymbols, compilation);

            var hasHierarchyError = false;
            foreach (var d in diagnostics)
            {
                ctx.ReportDiagnostic(d);
                if (d.Severity == DiagnosticSeverity.Error)
                {
                    hasHierarchyError = true;
                }
            }

            if (hasHierarchyError || model is null)
            {
                return;
            }

            var source = HierarchyStrategyEmitter.Emit(model);
            ctx.AddSource(model.TypeName + ".g", source);
        });
    }
}