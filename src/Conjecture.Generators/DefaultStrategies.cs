// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Generic;

using Microsoft.CodeAnalysis;

namespace Conjecture.Generators;

/// <summary>Finds the providers with <c>[DefaultStrategy]</c>, in this project and in the ones that it references.</summary>
internal static class DefaultStrategies
{
    /// <summary>The provider for each type, and what is wrong with the ones in this project that can't be used.</summary>
    internal static (Dictionary<ITypeSymbol, INamedTypeSymbol> Providers, List<(INamedTypeSymbol Provider, string Problem)> Problems) Find(
        Compilation compilation)
    {
        Dictionary<ITypeSymbol, INamedTypeSymbol> providers = new(SymbolEqualityComparer.Default);
        List<(INamedTypeSymbol, string)> problems = [];

        foreach (var provider in FindIn(compilation.Assembly.GlobalNamespace))
        {
            if (FindProblem(provider, compilation) is { } problem)
            {
                problems.Add((provider, problem));
                continue;
            }

            foreach (var type in GetTargets(provider))
            {
                if (providers.TryGetValue(type, out var other))
                {
                    problems.Add((provider, $"'{other.ToDisplayString()}' is already the default for '{type.ToDisplayString()}'"));
                }
                else
                {
                    providers.Add(type, provider);
                }
            }
        }

        // The defaults of this project win over those of a shared test library.
        foreach (var reference in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            if (!UsesConjecture(reference))
            {
                continue;
            }

            foreach (var provider in FindIn(reference.GlobalNamespace))
            {
                if (FindProblem(provider, compilation) is not null)
                {
                    continue;
                }

                foreach (var type in GetTargets(provider))
                {
                    if (!providers.ContainsKey(type))
                    {
                        providers.Add(type, provider);
                    }
                }
            }
        }

        return (providers, problems);
    }

    private static string? FindProblem(INamedTypeSymbol provider, Compilation compilation)
    {
        var targets = GetTargets(provider);
        return targets.Count == 0 ? "it doesn't implement IStrategyProvider<T>"
            : provider.IsAbstract ? "it is abstract"
            : IsGeneric(provider) ? "it is generic, or inside a generic type"
            : !compilation.IsSymbolAccessibleWithin(provider, compilation.Assembly) || provider.IsFileLocal ? "it is private. Make it internal or public"
            : !provider.InstanceConstructors.Any(c => c.Parameters.IsEmpty && compilation.IsSymbolAccessibleWithin(c, compilation.Assembly)) ? "it has no constructor without parameters"
            : targets.Find(static t => BuiltInTypes.IsSupported(t, static _ => false)) is { } builtIn
                ? $"Conjecture has a strategy for '{builtIn.ToDisplayString()}'. For other values, use [FromMethod] or [From<TProvider>] on the parameter"
            : null;
    }

    private static bool IsGeneric(INamedTypeSymbol type)
    {
        return type.IsGenericType || (type.ContainingType is { } outer && IsGeneric(outer));
    }

    private static List<ITypeSymbol> GetTargets(INamedTypeSymbol provider)
    {
        List<ITypeSymbol> targets = [];
        foreach (var implemented in provider.AllInterfaces)
        {
            if (implemented is { Name: "IStrategyProvider", TypeArguments.Length: 1, ContainingNamespace: { Name: "Conjecture", ContainingNamespace.IsGlobalNamespace: true } })
            {
                targets.Add(implemented.TypeArguments[0].WithNullableAnnotation(NullableAnnotation.None));
            }
        }

        return targets;
    }

    private static bool UsesConjecture(IAssemblySymbol assembly)
    {
        foreach (var module in assembly.Modules)
        {
            foreach (var reference in module.ReferencedAssemblies)
            {
                if (reference.Name == "Conjecture.Core")
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static IEnumerable<INamedTypeSymbol> FindIn(INamespaceOrTypeSymbol container)
    {
        foreach (var member in container.GetMembers())
        {
            if (member is INamedTypeSymbol { TypeKind: TypeKind.Class } type && SymbolHelpers.HasAttribute(type, "DefaultStrategyAttribute"))
            {
                yield return type;
            }

            if (member is INamespaceOrTypeSymbol inner)
            {
                foreach (var found in FindIn(inner))
                {
                    yield return found;
                }
            }
        }
    }
}