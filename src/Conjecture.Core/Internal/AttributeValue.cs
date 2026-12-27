// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Reflection;

namespace Conjecture.Internal;

/// <summary>
/// Turns what an attribute can hold into the type that a parameter has. The analyzer for rule CON116 says at compile time what
/// can't work here.
/// </summary>
internal static class AttributeValue
{
    /// <summary>The arguments that each <c>[Example]</c> and <c>[ExamplesFromMethod]</c> on a property gives, in the order of the code.</summary>
    /// <exception cref="ConjectureException">Thrown when one of them doesn't fit.</exception>
    [RequiresUnreferencedCode("Looks for the interfaces of a type, which may be trimmed.")]
    [RequiresDynamicCode("Uses MakeGenericMethod to make values of a type.")]
    internal static List<object?[]> GetExamples(MethodInfo method)
    {
        var parameters = method.GetParameters();
        return [.. method.GetCustomAttributes(inherit: false).SelectMany(IEnumerable<object?[]> (attribute) => attribute switch
        {
            ExampleAttribute example => [GetArguments(example, parameters)],
            ExamplesFromMethodAttribute examples => ExampleMethod.GetExamples(examples, method),
            _ => [],
        })];
    }

    /// <summary>The arguments for <paramref name="parameters"/> that an <c>[Example]</c> gives.</summary>
    /// <exception cref="ConjectureException">Thrown when they don't fit.</exception>
    [RequiresUnreferencedCode("Looks for the interfaces of a type, which may be trimmed.")]
    [RequiresDynamicCode("Uses MakeGenericMethod to make values of a type.")]
    internal static object?[] GetArguments(ExampleAttribute example, ParameterInfo[] parameters)
    {
        var given = example.Arguments;

        // The arguments can also be the items of a single collection.
        if (parameters.Length == 1 && GetElementType(parameters[0].ParameterType) is not null && given is not [null or Array])
        {
            given = [given];
        }

        return given.Length != parameters.Length
            ? throw new ConjectureException(
                $"[Example] has {Amount.Of(given.Length, "argument")}, but the property has {Amount.Of(parameters.Length, "parameter")}.")
            : [.. given.Zip(parameters, Convert)];

        static object? Convert(object? value, ParameterInfo parameter)
        {
            var type = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType()! : parameter.ParameterType;
            try
            {
                return ConvertTo(value, type);
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException or InvalidCastException)
            {
                throw new ConjectureException(
                    $"[Example] has {ValueDisplay.Format(value)} for parameter '{parameter.Name}', which can't be made into {TypeName.Of(type)}. {ex.Message}", ex);
            }
        }
    }

    [RequiresUnreferencedCode("Looks for the interfaces of a type, which may be trimmed.")]
    [RequiresDynamicCode("Uses MakeGenericMethod to make values of a type.")]
    private static object? ConvertTo(object? value, Type type)
    {
        if (value is null)
        {
            return type.IsValueType && Nullable.GetUnderlyingType(type) is null ? throw new InvalidCastException("It can't be null.") : null;
        }

        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsInstanceOfType(value) ? value
            : value is Array items && GetElementType(type) is { } element
                ? Call(nameof(ToCollection), element, type, items.Cast<object?>().Select(item => ConvertTo(item, element)).ToArray())
            : value is string address && type == typeof(Uri) ? new Uri(address, UriKind.RelativeOrAbsolute)
            : value is string && !Implements(type, typeof(INumberBase<>)) && Implements(type, typeof(IParsable<>)) ? Call(nameof(Parse), type, value)
            : !IsNumber(value) && value is not string ? throw new InvalidCastException($"It is {TypeName.Of(value.GetType())}.")
            : type.IsEnum && value is not (string or float or double) ? Enum.ToObject(type, value is char letter ? (int)letter : value)
            : Implements(type, typeof(INumberBase<>)) ? Call(nameof(ToNumber), type, value)
            : throw new InvalidCastException($"It is {TypeName.Of(value.GetType())}.");
    }

    private static bool IsNumber(object value)
    {
        return value is char or sbyte or byte or short or ushort or int or uint or long or ulong or float or double;
    }

    /// <summary>Makes a number from one of another type, or from text. Goes through text, so that 0.1 becomes exactly 0.1m.</summary>
    /// <exception cref="OverflowException">Thrown when the type doesn't have the number.</exception>
    internal static T ToNumber<T>(object value)
        where T : INumberBase<T>
    {
        // C# widens a float to its exact value.
        var exact = value is float number && typeof(T) == typeof(double) ? (double)number
            : value is char letter ? (int)letter
            : value;
        var text = exact is double or float ? ((IFormattable)exact).ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(exact, CultureInfo.InvariantCulture)!;
        var result = T.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

        // Only a number can be too large. "Infinity" is meant.
        return T.IsInfinity(result) && text.Any(char.IsAsciiDigit)
            ? throw new OverflowException($"{TypeName.Of(typeof(T))} has no {text}.")
            : result;
    }

    /// <summary>Reads a value the same way on every machine.</summary>
    internal static T Parse<T>(string text)
        where T : IParsable<T>
    {
        // These two would use the time zone of the machine.
        return typeof(T) == typeof(DateTime) ? (T)(object)DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            : typeof(T) == typeof(DateTimeOffset) ? (T)(object)DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal)
            : T.Parse(text, CultureInfo.InvariantCulture);
    }

    /// <summary>The type of the items, if an array can be made into <paramref name="type"/>.</summary>
    private static Type? GetElementType(Type type)
    {
        return type.IsSZArray ? type.GetElementType()
            : type is { IsConstructedGenericType: true, Namespace: "System.Collections.Generic" or "System.Collections.Immutable" } && type.GetGenericArguments() is [var element] ? element
            : null;
    }

    private static object ToCollection<T>(Type type, object?[] items)
    {
        T[] array = [.. items.Cast<T>()];
        return type.IsArray ? array
            : type.IsAssignableFrom(typeof(List<T>)) ? array.ToList()
            : type.IsAssignableFrom(typeof(HashSet<T>)) ? array.ToHashSet()
            : type == typeof(ImmutableArray<T>) ? ImmutableArray.Create(array)
            : type.IsAssignableFrom(typeof(ImmutableList<T>)) ? ImmutableList.Create(array)
            : throw new InvalidCastException("There is no way to make this collection from an array.");
    }

    private static bool Implements([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type, Type definition)
    {
        return type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == definition && i.GetGenericArguments()[0] == type);
    }

    // Keeps the exception type, because only some mean that the value doesn't fit.
    [RequiresUnreferencedCode("Looks up a method by its name.")]
    [RequiresDynamicCode("Uses MakeGenericMethod to make values of a type.")]
    private static object Call(string method, Type type, params object[] arguments)
    {
        return typeof(AttributeValue)
            .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(type)
            .Invoke(null, BindingFlags.DoNotWrapExceptions, null, arguments, null)!;
    }
}