// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Conjecture.Internal;

/// <summary>Writes the JSON types of .NET as JSON. Their own <see cref="object.ToString"/> leaves out the quotes of a string.</summary>
internal static class JsonText
{
    // The default escapes every letter outside of ASCII.
    private static readonly JsonWriterOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Returns <see langword="null"/> if <paramref name="value"/> isn't JSON.</summary>
    internal static string? Of(object value)
    {
        return value switch
        {
            JsonElement { ValueKind: JsonValueKind.Undefined } => "undefined",
            JsonElement element => element.GetRawText(),
            JsonDocument document => document.RootElement.GetRawText(),
            JsonNode node => Write(node),
            _ => null,
        };
    }

    private static string Write(JsonNode node)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, Options))
        {
            node.WriteTo(writer);
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }
}