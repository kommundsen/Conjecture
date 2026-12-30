// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;
using System.Text.Json;

namespace Conjecture.Internal;

/// <summary>
/// Finds changes to a JSON file that keep it valid JSON, such as a property that is missing or has another type. They get past the JSON
/// reader, so they test the code that uses what it read.
/// </summary>
internal static class JsonDamage
{
    // Half of an emoji. It is valid JSON, but .NET can't make a string of it.
    private const string HalfEmoji = "\"\\ud83d\"";

    // No limit for the depth, because a change can put a value into another array.
    private static readonly JsonReaderOptions Options =
        new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, MaxDepth = int.MaxValue };

    // Such a name often fails for a reason that hides the others, because .NET throws as soon as it reads the name.
    private const ulong HalfEmojiNameRarity = 20;

    // Around the limits of int, long and double.
    private static readonly string[] Numbers = ["0", "-1", "1", "0.5", "2147483648", "9223372036854775808", "1e400"];
    private static readonly string[] Texts = ["\"\"", "\" \"", "\"0\"", "\"\\u0000\"", HalfEmoji];

    // The first ones are the simplest to understand, so the shrinker gets there.
    private enum Change
    {
        Remove,
        SetNull,
        SetOtherType,
        SetOtherValue,
        Repeat,
        Rename,
    }

    /// <summary>
    /// The values in <paramref name="file"/>, or <see langword="null"/> if it isn't a JSON object or array. A text with only a number is
    /// valid JSON too, but nobody means that.
    /// </summary>
    internal static List<Value>? FindInObjectOrArray(ReadOnlySpan<byte> file)
    {
        return Find(file) is [{ Type: JsonTokenType.StartArray or JsonTokenType.StartObject }, ..] values ? values : null;
    }

    /// <summary>The values in <paramref name="file"/>, or <see langword="null"/> if it isn't valid JSON.</summary>
    internal static List<Value>? Find(ReadOnlySpan<byte> file)
    {
        var offset = file.StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
        Utf8JsonReader reader = new(file[offset..], Options);
        List<Value> values = [];
        Stack<int> open = [];
        var name = -1;
        var nameEnd = -1;
        try
        {
            while (reader.Read())
            {
                var start = offset + (int)reader.TokenStartIndex;
                var end = offset + (int)reader.BytesConsumed;
                switch (reader.TokenType)
                {
                    case JsonTokenType.PropertyName:
                        // The consumed bytes include the colon.
                        (name, nameEnd) = (start, start + reader.ValueSpan.Length + 2);
                        break;
                    case JsonTokenType.EndArray or JsonTokenType.EndObject:
                        var closed = open.Pop();
                        values[closed] = values[closed] with { End = end };
                        break;
                    default:
                        var parent = open.TryPeek(out var container) ? container : -1;
                        values.Add(new(parent, start, end, name, nameEnd, reader.TokenType));
                        name = -1;
                        if (reader.TokenType is JsonTokenType.StartArray or JsonTokenType.StartObject)
                        {
                            open.Push(values.Count - 1);
                        }

                        break;
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return values;
    }

    /// <summary>Draws a change to the value at <paramref name="index"/>.</summary>
    internal static Replacement Draw(ConjectureData data, ReadOnlySpan<byte> file, List<Value> values, int index)
    {
        var value = values[index];
        var raw = Encoding.UTF8.GetString(file[value.Start..value.End]);
        var path = PathTo(file, values, index);
        var otherTypes = OtherTypes(value.Type, raw);
        var otherValues = OtherValues(value.Type, raw);

        // In the order of Change.
        switch ((Change)DrawOne(data,
        [
            value.Parent >= 0,
            value.Type != JsonTokenType.Null,
            true,
            Array.Exists(otherValues, text => text != raw),
            value.Parent >= 0,
            value.HasName,
        ]))
        {
            case Change.Remove:
                var (from, to) = WithComma(values, index);
                return new(from, to, "", DamageNotes.DamageKind.ValueRemoved, $"{path} removed");
            case Change.Repeat:
                var item = Encoding.UTF8.GetString(file[value.ItemStart..value.End]);
                return new(value.End, value.End, $",{item}", DamageNotes.DamageKind.ValueRepeated, $"{path} repeated");
            case Change.Rename:
                var name = Encoding.UTF8.GetString(file[value.Name..value.NameEnd]);
                var other = DrawName(data, name);
                return new(value.Name, value.NameEnd, other, DamageNotes.DamageKind.Renamed, $"{path} renamed to {other}");
            case Change.SetNull:
                return Set("null");
            case Change.SetOtherType:
                return Set(DrawText(data, otherTypes, raw));
            default:
                return Set(DrawText(data, otherValues, raw));
        }

        Replacement Set(string text)
        {
            return new(value.Start, value.End, text, DamageNotes.DamageKind.ValueSet, $"{path} set to {Shorten(text)} instead of {Shorten(raw)}");
        }
    }

    private static string DrawName(ConjectureData data, string current)
    {
        string[] names = current is "\"\"" ? ["\"x\""] : [$"{current[..^1]}x\"", "\"\""];
        var choice = data.NextInteger(0, HalfEmojiNameRarity - 1);
        return choice == HalfEmojiNameRarity - 1 && current != HalfEmoji ? HalfEmoji : names[choice % (ulong)names.Length];
    }

    private static string DrawText(ConjectureData data, string?[] texts, string current)
    {
        return texts[DrawOne(data, Array.ConvertAll(texts, text => text is not null && text != current))]!;
    }

    /// <summary>
    /// Draws the index of an element that is <see langword="true"/>. An index means the same whatever the others are, so when the shrinker
    /// leaves out a change, the later ones to the same value stay as they are.
    /// </summary>
    private static int DrawOne(ConjectureData data, ReadOnlySpan<bool> fits)
    {
        var last = (ulong)fits.Length - 1;
        if (data.Random is { } random)
        {
            var left = random.Below(fits.Count(true));
            var chosen = 0;
            while (!fits[chosen] || left-- > 0)
            {
                chosen++;
            }

            return (int)data.NextInteger(0, last, (ulong)chosen);
        }

        var index = (int)data.NextInteger(0, last);
        var before = fits[..(index + 1)].LastIndexOf(true);
        return before >= 0 ? before : fits.IndexOf(true);
    }

    // The same place is the same text for each type, or null if it has that type already.
    private static string?[] OtherTypes(JsonTokenType type, string raw)
    {
        var isText = type is JsonTokenType.String;
        var isNumber = type is JsonTokenType.Number;
        var isArray = type is JsonTokenType.StartArray;
        var isObject = type is JsonTokenType.StartObject;
        return
        [
            isNumber ? null : "0",
            isText ? null : "\"x\"",
            isNumber ? $"\"{raw}\"" : null,
            isText || isNumber || isArray || isObject ? "true" : null,
            isArray ? null : "[]",
            isObject ? null : "{}",
            isText || isObject ? $"[{raw}]" : null,
        ];
    }

    private static string[] OtherValues(JsonTokenType type, string raw)
    {
        return type switch
        {
            JsonTokenType.String => [.. Texts, $"{raw[..^1]}x\""],
            JsonTokenType.Number => Numbers,
            JsonTokenType.True => ["false"],
            JsonTokenType.False => ["true"],
            JsonTokenType.StartArray => ["[]", "[null]"],
            JsonTokenType.StartObject => ["{}"],
            _ => [],
        };
    }

    /// <summary>What to remove, so that the commas are still right: everything up to the next value, or from the one before.</summary>
    private static (int From, int To) WithComma(List<Value> values, int index)
    {
        var value = values[index];
        var next = values.FindIndex(index + 1, other => other.Parent == value.Parent);
        if (next >= 0)
        {
            return (value.ItemStart, values[next].ItemStart);
        }

        var previous = values.FindLastIndex(index - 1, index, other => other.Parent == value.Parent);
        return previous >= 0 ? (values[previous].End, value.End) : (value.ItemStart, values[value.Parent].End - 1);
    }

    /// <summary>Where the value is, written as in the messages of <see cref="JsonException"/>, such as <c>$.lines[0].price</c>.</summary>
    private static string PathTo(ReadOnlySpan<byte> file, List<Value> values, int index)
    {
        var path = "";
        for (var i = index; values[i].Parent >= 0; i = values[i].Parent)
        {
            var value = values[i];
            if (value.HasName)
            {
                var name = Encoding.UTF8.GetString(file[(value.Name + 1)..(value.NameEnd - 1)]);
                path = (name.Length > 0 && name.All(static c => char.IsLetterOrDigit(c) || c == '_') ? $".{name}" : $"['{name}']") + path;
            }
            else
            {
                path = $"[{values.Take(i).Count(other => other.Parent == value.Parent)}]{path}";
            }
        }

        return $"${path}";
    }

    /// <summary>Shortens JSON for a message, which should stay on one line.</summary>
    private static string Shorten(string text)
    {
        const int longest = 40;
        return text[0] switch
        {
            _ when text.Length <= longest && !text.Contains('\n') => text,
            '{' => "{...}",
            '[' => "[...]",
            _ => $"{text[..(char.IsHighSurrogate(text[longest - 1]) ? longest - 1 : longest)]}...",
        };
    }

    /// <summary>A value in a JSON file. Positions count in bytes.</summary>
    /// <param name="Parent">The index of the array or object that it is in, or -1.</param>
    /// <param name="Start">Where it starts.</param>
    /// <param name="End">Where it ends.</param>
    /// <param name="Name">Where the name of the property starts, or -1.</param>
    /// <param name="NameEnd">Where that name ends.</param>
    /// <param name="Type">The token that it starts with.</param>
    internal readonly record struct Value(int Parent, int Start, int End, int Name, int NameEnd, JsonTokenType Type)
    {
        internal bool HasName => Name >= 0;

        /// <summary>Where the value starts, with its name if it has one.</summary>
        internal int ItemStart => HasName ? Name : Start;
    }

    /// <summary>A change: the bytes from <paramref name="From"/> up to <paramref name="To"/> become <paramref name="Text"/>.</summary>
    internal readonly record struct Replacement(int From, int To, string Text, DamageNotes.DamageKind Kind, string Description);
}