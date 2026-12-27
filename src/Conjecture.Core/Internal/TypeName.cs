// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Writes the name of a type like C# does.</summary>
internal static class TypeName
{
    private static readonly Dictionary<Type, string> Aliases = new()
    {
        [typeof(int)] = "int",
        [typeof(bool)] = "bool",
        [typeof(double)] = "double",
        [typeof(float)] = "float",
        [typeof(string)] = "string",
        [typeof(byte)] = "byte",
        [typeof(sbyte)] = "sbyte",
        [typeof(ushort)] = "ushort",
        [typeof(byte[])] = "byte[]",
        [typeof(long)] = "long",
        [typeof(short)] = "short",
        [typeof(uint)] = "uint",
        [typeof(ulong)] = "ulong",
        [typeof(char)] = "char",
        [typeof(decimal)] = "decimal",
        [typeof(object)] = "object",
    };

    internal static string Of(Type type)
    {
        if (Aliases.TryGetValue(type, out var alias))
        {
            return alias;
        }

        if (type.IsArray)
        {
            return $"{Of(type.GetElementType()!)}[]";
        }

        var nullableUnderlying = Nullable.GetUnderlyingType(type);
        if (nullableUnderlying is not null)
        {
            return $"{Of(nullableUnderlying)}?";
        }

        if (!type.IsGenericType)
        {
            return type.Name;
        }

        var baseName = type.Name.Split('`')[0];
        var args = string.Join(", ", type.GetGenericArguments().Select(Of));
        return type.IsValueType && baseName == "ValueTuple" && type.GetGenericArguments().Length is > 1 and < 8 ? $"({args})" : $"{baseName}<{args}>";
    }
}