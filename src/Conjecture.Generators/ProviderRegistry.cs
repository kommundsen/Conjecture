// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Immutable;

using Microsoft.CodeAnalysis;

namespace Conjecture.Generators;

/// <summary>
/// Builds a compile-time registry mapping target types to their <c>IStrategyProvider&lt;T&gt;</c>
/// implementations, enabling AOT-safe member classification without runtime reflection.
/// </summary>
internal static class ProviderRegistry
{
    /// <summary>
    /// Scans all assemblies in <paramref name="compilation"/> for types whose name ends with
    /// <c>StrategyProvider</c>, carry <c>[GenerateStrategy]</c>, and implement <c>IStrategyProvider&lt;T&gt;</c>.
    /// Returns a dictionary keyed by the fully-qualified target type name.
    /// </summary>
    internal static ImmutableDictionary<string, string> Build(Compilation compilation)
    {
        var openInterface =
            compilation.GetTypeByMetadataName("Conjecture.IStrategyProvider`1");

        if (openInterface is null)
        {
            return ImmutableDictionary<string, string>.Empty;
        }

        var builder =
            ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);

        CollectFromNamespace(compilation.Assembly.GlobalNamespace, openInterface, builder);

        foreach (var reference in compilation.References)
        {
            if (compilation.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol assembly)
            {
                CollectFromNamespace(assembly.GlobalNamespace, openInterface, builder);
            }
        }

        return builder.ToImmutable();
    }

    private static void CollectFromNamespace(
        INamespaceSymbol ns,
        INamedTypeSymbol openInterface,
        ImmutableDictionary<string, string>.Builder builder)
    {
        foreach (var type in ns.GetTypeMembers())
        {
            if (!type.Name.EndsWith("StrategyProvider", StringComparison.Ordinal))
            {
                continue;
            }

            if (!SymbolHelpers.HasGenerateStrategyAttribute(type))
            {
                continue;
            }

            foreach (var iface in type.AllInterfaces)
            {
                if (!iface.IsGenericType)
                {
                    continue;
                }

                if (!SymbolEqualityComparer.Default.Equals(iface.OriginalDefinition, openInterface))
                {
                    continue;
                }

                var targetType = iface.TypeArguments[0];
                var targetFqn = targetType.ToDisplayString(TypeModelExtractor.TypeNameFormat);
                var providerFqn = type.ToDisplayString(TypeModelExtractor.TypeNameFormat);

                if (!builder.ContainsKey(targetFqn))
                {
                    builder.Add(targetFqn, providerFqn);
                }

                break;
            }
        }

        foreach (var subNamespace in ns.GetNamespaceMembers())
        {
            CollectFromNamespace(subNamespace, openInterface, builder);
        }
    }

}