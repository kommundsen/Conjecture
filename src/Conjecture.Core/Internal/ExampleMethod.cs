// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Conjecture.Internal;

/// <summary>
/// Gets the examples of an <c>[ExamplesFromMethod]</c>. The analyzer for rule CON116 says at compile time what can't work here.
/// </summary>
internal static class ExampleMethod
{
    /// <summary>The arguments of each example.</summary>
    /// <exception cref="ConjectureException">Thrown when the method doesn't fit the property, or throws.</exception>
    [RequiresUnreferencedCode("Accesses declaring type methods via reflection.")]
    internal static List<object?[]> GetExamples(ExamplesFromMethodAttribute attribute, MethodInfo property)
    {
        var name = $"[ExamplesFromMethod(\"{attribute.MethodName}\")]";
        try
        {
            var parameters = property.GetParameters();
            var method = NamedMethod.Find(property.DeclaringType, attribute.MethodName, name);
            if (!GetItemTypes(method.ReturnType).Any(type => Fits(type, parameters)))
            {
                throw new InvalidOperationException($"{name} gives {TypeName.Of(method.ReturnType)}, but the property needs {Describe(parameters)}.");
            }

            var items = (IEnumerable?)method.Invoke(null, BindingFlags.DoNotWrapExceptions, null, null, null)
                ?? throw new InvalidOperationException($"{name} gives null instead of examples.");
            List<object?[]> examples = [];
            foreach (var item in items)
            {
                examples.Add(parameters.Length == 1 ? [item] : GetItems((ITuple)item));
            }

            return examples.Count == 0 ? throw new InvalidOperationException($"{name} gives no examples.") : examples;
        }
        catch (Exception ex)
        {
            var cause = ex is TypeInitializationException { InnerException: { } inner } ? inner : ex;
            throw new ConjectureException(cause.Message.StartsWith(name, StringComparison.Ordinal) ? cause.Message : $"{name} failed. {cause.Message}", cause);
        }
    }

    private static bool Fits(Type item, ParameterInfo[] parameters)
    {
        // A property with one parameter can take a tuple.
        Type[] given = parameters.Length == 1 ? [item] : [.. GetTupleTypes(item)];
        return given.Length > 0 && given.Length == parameters.Length && given.Zip(parameters.Select(GetParameterType), CanHold).All(static fits => fits);
    }

    private static bool CanHold(Type given, Type type)
    {
        return given.IsAssignableTo(type) || given == Nullable.GetUnderlyingType(type);
    }

    private static Type GetParameterType(ParameterInfo parameter)
    {
        return parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType()! : parameter.ParameterType;
    }

    private static IEnumerable<Type> GetItemTypes([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type)
    {
        return type.GetInterfaces().Append(type)
            .Where(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            .Select(static i => i.GetGenericArguments()[0]);
    }

    // The eighth type of a ValueTuple is another one, with the rest.
    private static IEnumerable<Type> GetTupleTypes(Type type)
    {
        return !type.IsValueType || !type.IsGenericType || !type.IsAssignableTo(typeof(ITuple)) ? []
            : type.GetGenericArguments() is { Length: 8 } types ? types[..7].Concat(GetTupleTypes(types[7]))
            : type.GetGenericArguments();
    }

    private static object?[] GetItems(ITuple tuple)
    {
        return [.. Enumerable.Range(0, tuple.Length).Select(i => tuple[i])];
    }

    private static string Describe(ParameterInfo[] parameters)
    {
        return parameters switch
        {
            [] => "parameters",
            [var single] => $"IEnumerable<{TypeName.Of(GetParameterType(single))}>",
            _ => $"IEnumerable<({string.Join(", ", parameters.Select(static p => $"{TypeName.Of(GetParameterType(p))} {p.Name}"))})>",
        };
    }
}