// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Conjecture.Internal;

/// <summary>
/// Finds the members that <see cref="DispatchProxy"/> can't implement. It boxes each argument and answer, and it drops the marker that
/// <c>init</c> puts on a setter. Without this check, the runtime reports an invalid program or type.
/// </summary>
internal static class ProxyLimits
{
    private static readonly ConcurrentDictionary<Type, string?> Problems = new();

    /// <summary>Why the interface can't be implemented, such as "its method Write uses a Span", or <see langword="null"/> if it can.</summary>
    [RequiresUnreferencedCode("Reads the members of an interface, which may be trimmed.")]
    internal static string? FindProblem(Type type)
    {
        return Problems.GetOrAdd(type, FindFirstProblem);
    }

    [RequiresUnreferencedCode("Reads the members of an interface, which may be trimmed.")]
    private static string? FindFirstProblem(Type type)
    {
        return type.GetInterfaces()
            .Prepend(type)
            .SelectMany(static face => face.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            .Select(DescribeProblem)
            .FirstOrDefault(static problem => problem is not null);
    }

    private static string? DescribeProblem(MethodInfo method)
    {
        return method.ReturnParameter.GetRequiredCustomModifiers().Length > 0 && !method.ReturnType.IsByRef
            ? $"its property {method.Name.Replace("set_", "", StringComparison.Ordinal)} has init"
            : method.ReturnType.IsByRef
            ? $"{NameOf(method)} returns a reference"
            : method.GetParameters().Select(static parameter => parameter.ParameterType).Append(method.ReturnType).FirstOrDefault(IsRefStruct) is { } refStruct
            ? $"{NameOf(method)} uses {TypeName.Of(refStruct.IsByRef ? refStruct.GetElementType()! : refStruct)}, which is a ref struct"
            : method.GetGenericArguments().Any(static argument => argument.GenericParameterAttributes.HasFlag(GenericParameterAttributes.AllowByRefLike))
            ? $"{NameOf(method)} allows a ref struct"
            : null;
    }

    private static bool IsRefStruct(Type type)
    {
        return type.IsByRef ? type.GetElementType()!.IsByRefLike : type.IsByRefLike;
    }

    private static string NameOf(MethodInfo method)
    {
        return method.IsSpecialName && method.Name.IndexOf('_') is var end and > 0
            ? $"its property {method.Name[(end + 1)..]}"
            : $"its method {method.Name}";
    }
}
