// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Built-in <see cref="IValueFormatter{T}"/> instances for common primitive types.</summary>
internal static class BuiltInFormatters
{
    /// <summary>Formatter for <see cref="int"/> values.</summary>
    public static IValueFormatter<int> Int32 { get; } = new Int32Formatter();
    /// <summary>Formatter for <see cref="bool"/> values.</summary>
    public static IValueFormatter<bool> Boolean { get; } = new BooleanFormatter();
    /// <summary>Formatter for <see cref="double"/> values.</summary>
    public static IValueFormatter<double> Double { get; } = new DoubleFormatter();
    /// <summary>Formatter for <see cref="float"/> values.</summary>
    public static IValueFormatter<float> Single { get; } = new SingleFormatter();
    /// <summary>Formatter for <see cref="string"/> values.</summary>
    public static IValueFormatter<string> String { get; } = new StringFormatter();
    /// <summary>Formatter for <see cref="byte"/> array values.</summary>
    public static IValueFormatter<byte[]> ByteArray { get; } = new ByteArrayFormatter();

    private sealed class Int32Formatter : IValueFormatter<int>
    {
        public string Format(int value)
        {
            return value.ToString();
        }
    }

    private sealed class BooleanFormatter : IValueFormatter<bool>
    {
        public string Format(bool value)
        {
            return value ? "true" : "false";
        }
    }

    private sealed class DoubleFormatter : IValueFormatter<double>
    {
        public string Format(double value)
        {
            return value.ToString("G", CultureInfo.InvariantCulture);
        }
    }

    private sealed class SingleFormatter : IValueFormatter<float>
    {
        public string Format(float value)
        {
            return value.ToString("G", CultureInfo.InvariantCulture) + "f";
        }
    }

    private sealed class StringFormatter : IValueFormatter<string>
    {
        public string Format(string value)
        {
            return ValueDisplay.FormatText(value);
        }
    }

    private sealed class ByteArrayFormatter : IValueFormatter<byte[]>
    {
        public string Format(byte[] value)
        {
            return DamageNotes.Describe(value) ?? $"new byte[] {{ {Join(value, value.Length, b => $"0x{b:X2}")} }}";
        }
    }

    private static string FormatElement<T>(T element)
    {
        return FormatterRegistry.Get<T>()?.Format(element!) ?? ValueDisplay.Format(element);
    }

    private static string FormatSequence<T>(IReadOnlyCollection<T> items, char open, char close)
    {
        return $"{open}{Join(items, items.Count, FormatElement)}{close}";
    }

    private static string Join<T>(IEnumerable<T> items, int count, Func<T, string> format)
    {
        List<string> texts = [];
        foreach (var item in items)
        {
            if (ValueDisplay.Omitted(count, texts.Count) is { } omitted)
            {
                texts.Add(omitted);
                break;
            }

            texts.Add(format(item));
        }

        return string.Join(", ", texts);
    }

    internal sealed class ListFormatter<T> : IValueFormatter<List<T>>
    {
        public string Format(List<T> value)
        {
            return FormatSequence(value, '[', ']');
        }
    }

    internal sealed class HashSetFormatter<T> : IValueFormatter<HashSet<T>>
    {
        public string Format(HashSet<T> value)
        {
            return FormatSequence(value, '{', '}');
        }
    }

    internal sealed class DictionaryFormatter<TKey, TValue> : IValueFormatter<Dictionary<TKey, TValue>>
        where TKey : notnull
    {
        public string Format(Dictionary<TKey, TValue> value)
        {
            return $"{{{Join(value, value.Count, kv => $"{FormatElement(kv.Key)}: {FormatElement(kv.Value)}")}}}";
        }
    }

    internal sealed class TupleFormatter<T1, T2> : IValueFormatter<(T1, T2)>
    {
        public string Format((T1, T2) value)
        {
            return $"({FormatElement(value.Item1)}, {FormatElement(value.Item2)})";
        }
    }
}