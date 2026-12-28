// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Conjecture.Internal;

/// <summary>
/// Strategies for the JSON types of .NET. They make text and parse it, as a program does with what it receives.
/// A value nests at most <see cref="MaxDepth"/> deep, and shrinks toward <c>null</c>, or <c>false</c> where that isn't possible.
/// </summary>
internal static class JsonStrategies
{
    private const int MaxDepth = 4;
    private const int MaxSize = 5;

    private static readonly Strategy<string> Names = Strategy.Strings().Select(Quote);

    private static readonly Strategy<string> Scalars = Strategy.OneOf(
        Strategy.ElementOf(["false", "true"]),
        Strategy.Integers<long>().Select(static number => number.ToString(CultureInfo.InvariantCulture)),
        Strategy.Doubles(double.MinValue, double.MaxValue).Select(static number => number.ToString("R", CultureInfo.InvariantCulture)),
        Names);

    private static readonly Strategy<string> Any = Strategy.Recursive(
        Strategy.OneOf(Strategy.Constant("null"), Scalars),
        static inner => Strategy.OneOf(Strategy.Constant("null"), Scalars, ArraysOf(inner), ObjectsOf(inner)),
        MaxDepth - 1);

    private static readonly Strategy<string> Arrays = ArraysOf(Any);

    private static readonly Strategy<string> Objects = ObjectsOf(Any);

    internal static Strategy<JsonElement> Elements()
    {
        return Any.Select(static text => JsonElement.Parse(text));
    }

    internal static Strategy<JsonDocument> Documents()
    {
        return Any.Select(static text => JsonDocument.Parse(text));
    }

    /// <summary>Any node. It is never <see langword="null"/>, which is what the JSON value <c>null</c> would be.</summary>
    internal static Strategy<JsonNode> Nodes()
    {
        return Strategy.OneOf(Scalars, Arrays, Objects).Select(static text => JsonNode.Parse(text)!);
    }

    internal static Strategy<JsonValue> ScalarNodes()
    {
        return Scalars.Select(static text => JsonNode.Parse(text)!.AsValue());
    }

    internal static Strategy<JsonArray> ArrayNodes()
    {
        return Arrays.Select(static text => JsonNode.Parse(text)!.AsArray());
    }

    internal static Strategy<JsonObject> ObjectNodes()
    {
        return Objects.Select(static text => JsonNode.Parse(text)!.AsObject());
    }

    private static Strategy<string> ArraysOf(Strategy<string> items)
    {
        return Strategy.Lists(items, 0, MaxSize).Select(static list => $"[{string.Join(",", list)}]");
    }

    private static Strategy<string> ObjectsOf(Strategy<string> values)
    {
        return Strategy.Dictionaries(Names, values, 0, MaxSize)
            .Select(static members => $"{{{string.Join(",", members.Select(static member => $"{member.Key}:{member.Value}"))}}}");
    }

    /// <summary>Writes a JSON string. It escapes characters that can't be seen, because a failure shows this text.</summary>
    private static string Quote(string text)
    {
        StringBuilder json = new("\"");
        foreach (var rune in text.EnumerateRunes())
        {
            _ = rune.Value switch
            {
                '"' => json.Append("\\\""),
                '\\' => json.Append(@"\\"),
                '\n' => json.Append(@"\n"),
                '\r' => json.Append(@"\r"),
                '\t' => json.Append(@"\t"),
                _ when rune.Value == ' ' || TextEscaper.IsVisible(rune, hasBase: false) => json.Append(rune.ToString()),
                _ => rune.ToString().Aggregate(json, static (all, unit) => all.Append(CultureInfo.InvariantCulture, $"\\u{(int)unit:X4}")),
            };
        }

        return json.Append('"').ToString();
    }
}