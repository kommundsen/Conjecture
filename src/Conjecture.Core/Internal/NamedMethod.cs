// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Conjecture.Internal;

/// <summary>Finds the method that <c>[FromMethod]</c> or <c>[ExamplesFromMethod]</c> names. The analyzers have the same rules.</summary>
internal static class NamedMethod
{
    /// <exception cref="InvalidOperationException">Thrown when there is no such method, or it can't be called without arguments.</exception>
    [RequiresUnreferencedCode("Accesses declaring type methods via reflection.")]
    internal static MethodInfo Find(Type? testClass, string methodName, string attribute)
    {
        if (testClass is null)
        {
            throw new InvalidOperationException($"{attribute} needs a method in a class.");
        }

        var method = testClass.GetMethod(
            methodName,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);

        return method is null ? throw new InvalidOperationException($"{attribute} needs a method with that name in {TypeName.Of(testClass)}.")
            : !method.IsStatic ? throw new InvalidOperationException($"{attribute} needs a static method.")
            : method.GetParameters().Length > 0 || method.IsGenericMethod ? throw new InvalidOperationException($"{attribute} needs a method without parameters.")
            : method;
    }
}