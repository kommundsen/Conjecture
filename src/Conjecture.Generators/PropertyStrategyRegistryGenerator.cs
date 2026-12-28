// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Conjecture.Generators;

/// <summary>Incremental source generator that emits an AOT-safe <c>ConjectureStrategyRegistry.g.cs</c> for <c>[PropertyTest]</c> methods whose parameter types have a known <c>IStrategyProvider&lt;T&gt;</c>.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class PropertyStrategyRegistryGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var propertyMethods = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => IsPropertyMethodCandidate(node),
                transform: static (ctx, _) => TryGetPropertyMethodSymbol(ctx))
            .Where(static m => m is not null)
            .Select(static (m, _) => m!);

        var registry =
            context.CompilationProvider.Select(static (compilation, _) => ProviderRegistry.Build(compilation));

        IncrementalValuesProvider<(string TypeFqn, string ProviderFqn)> pairs =
            propertyMethods
                .Combine(registry)
                .SelectMany(static (item, _) =>
                {
                    var method = item.Left;
                    var reg = item.Right;
                    List<(string, string)> result = [];
                    foreach (var param in method.Parameters)
                    {
                        AddProviders(param.Type, reg, result);
                    }

                    return result;
                });

        var collected =
            pairs.Collect();

        context.RegisterSourceOutput(collected, static (ctx, allPairs) =>
        {
            if (allPairs.IsEmpty)
            {
                return;
            }

            // Deduplicate by type FQN
            Dictionary<string, string> unique = new(StringComparer.Ordinal);
            foreach ((var typeFqn, var providerFqn) in allPairs)
            {
                if (!unique.ContainsKey(typeFqn))
                {
                    unique[typeFqn] = providerFqn;
                }
            }

            var source = EmitRegistry(unique);
            ctx.AddSource("ConjectureStrategyRegistry.g.cs", source);
        });
    }

    // Also of the types that the type is made of, such as the element type of a list.
    private static void AddProviders(
        ITypeSymbol type, ImmutableDictionary<string, string> registry, List<(string TypeFqn, string ProviderFqn)> result)
    {
        var typeFqn = type.ToDisplayString(TypeModelExtractor.TypeNameFormat);
        if (registry.TryGetValue(typeFqn, out var providerFqn))
        {
            result.Add((typeFqn, providerFqn));
        }
        else if (type is not INamedTypeSymbol named || !BuiltInTypes.IsUnion(named))
        {
            foreach (var part in BuiltInTypes.GetParts(type) ?? [])
            {
                AddProviders(part, registry, result);
            }
        }
    }

    internal static bool IsPropertyMethodCandidate(SyntaxNode node)
    {
        if (node is not MethodDeclarationSyntax method || method.AttributeLists.Count == 0)
        {
            return false;
        }

        foreach (var attrList in method.AttributeLists)
        {
            foreach (var attr in attrList.Attributes)
            {
                var name = attr.Name.ToString();
                if (name is "PropertyTest" or "PropertyTestAttribute")
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static IMethodSymbol? TryGetPropertyMethodSymbol(GeneratorSyntaxContext ctx)
    {
        var markerInterface =
            ctx.SemanticModel.Compilation.GetTypeByMetadataName("Conjecture.IPropertyTest");

        var method = (MethodDeclarationSyntax)ctx.Node;
        foreach (var attrList in method.AttributeLists)
        {
            foreach (var attr in attrList.Attributes)
            {
                var info = ctx.SemanticModel.GetSymbolInfo(attr);
                var sym = info.Symbol;
                if (sym is null && info.CandidateSymbols.Length > 0)
                {
                    sym = info.CandidateSymbols[0];
                }

                var attrType = sym?.ContainingType;
                if (attrType is null)
                {
                    continue;
                }

                if (markerInterface is null)
                {
                    if (attrType.Name == "PropertyTestAttribute")
                    {
                        return ctx.SemanticModel.GetDeclaredSymbol(method) as IMethodSymbol;
                    }

                    continue;
                }

                foreach (var iface in attrType.AllInterfaces)
                {
                    if (SymbolEqualityComparer.Default.Equals(iface, markerInterface))
                    {
                        return ctx.SemanticModel.GetDeclaredSymbol(method) as IMethodSymbol;
                    }
                }
            }
        }

        return null;
    }

    private static string EmitRegistry(Dictionary<string, string> pairs)
    {
        StringBuilder sb = new();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.");
        sb.AppendLine();
        sb.AppendLine("using System.Runtime.CompilerServices;");
        sb.AppendLine();
        sb.AppendLine("namespace Conjecture.Generated;");
        sb.AppendLine();
        sb.AppendLine("internal static class ConjectureStrategyRegistry");
        sb.AppendLine("{");
        sb.AppendLine("    [ModuleInitializer]");
        sb.AppendLine("    internal static void Register()");
        sb.AppendLine("    {");
        sb.AppendLine("        global::Conjecture.Generated.StrategyRegistry.RegisterParameterResolver(Resolve);");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    private static object? Resolve(global::System.Type type)");
        sb.AppendLine("    {");
        foreach (var pair in pairs)
        {
            sb.AppendLine($"        if (type == typeof(global::{pair.Key}))");
            sb.AppendLine($"            return ((global::Conjecture.IStrategyProvider<global::{pair.Key}>)new global::{pair.Value}()).Create();");
        }

        sb.AppendLine("        return null;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }
}