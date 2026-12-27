// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Linq;

using Microsoft.CodeAnalysis;

namespace Conjecture.Analyzers;

/// <summary>Finds the method that <c>[FromMethod]</c> or <c>[ExamplesFromMethod]</c> names, as <c>NamedMethod</c> in <c>Conjecture.Core</c> does.</summary>
internal static class NamedMethod
{
    internal static (IMethodSymbol? Method, string? Problem) Find(INamedTypeSymbol testClass, string name)
    {
        var methods = testClass.GetMembers(name).OfType<IMethodSymbol>().ToList();
        return methods.Count switch
        {
            0 => (null, $"'{testClass.Name}' has no method '{name}'"),
            > 1 => (null, $"'{testClass.Name}' has several methods '{name}'"),
            _ when !methods[0].IsStatic => (null, $"'{name}' isn't static"),
            _ when methods[0].Parameters.Length > 0 || methods[0].IsGenericMethod => (null, $"'{name}' has parameters"),
            _ => (methods[0], null),
        };
    }
}