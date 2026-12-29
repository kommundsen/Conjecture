// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Unicode;

namespace Conjecture.Internal;

/// <summary>Remembers what was changed in a damaged file, because nobody finds that in a list of its bytes.</summary>
internal static class DamageNotes
{
    private static readonly ConditionalWeakTable<byte[], Note> Notes = [];

    /// <summary>All control characters of ASCII but tabs and line breaks.</summary>
    private static readonly SearchValues<byte> NotInText =
        SearchValues.Create([.. Enumerable.Range(0, 32).Append(127).Select(static i => (byte)i).Except("\t\r\n"u8.ToArray())]);

    internal static void Add(byte[] damaged, Note note)
    {
        Notes.Add(damaged, note);
    }

    /// <summary>What to show for <paramref name="value"/>, or <see langword="null"/> if it is no damaged file.</summary>
    internal static string? Describe(byte[] value)
    {
        if (!Notes.TryGetValue(value, out var note))
        {
            return null;
        }

        var isText = Utf8.IsValid(note.Valid) && !note.Valid.AsSpan().ContainsAny(NotInText);
        var changes = note.Changes.Select(change => isText && change is { Before: { } before, After: { } after }
            ? $"{change.Text}, {Show(before)} became {Show(after)}"
            : change.Text);
        return $"valid file of {Amount.Of(note.Valid.Length, "byte")}: {string.Join(", then ", changes)}";
    }

    /// <summary>The kinds of the changes for the summary, or <see langword="null"/> if <paramref name="value"/> is no damaged file.</summary>
    internal static IEnumerable<ValueKind>? KindsOf(byte[] value)
    {
        return Notes.TryGetValue(value, out var note)
            ? note.Changes.Select(static change => change.Kind switch
            {
                DamageKind.Set => new ValueKind(1, "bytes set"),
                DamageKind.CutOff => new(2, "cut off"),
                DamageKind.Removed => new(3, "bytes removed"),
                DamageKind.Repeated => new(4, "bytes repeated"),
                DamageKind.ValueSet => new(5, "JSON values set"),
                DamageKind.ValueRemoved => new(6, "JSON values removed"),
                DamageKind.ValueRepeated => new(7, "JSON values repeated"),
                _ => new(8, "JSON properties renamed"),
            })
            : null;
    }

    private static string Show(Excerpt excerpt)
    {
        StringBuilder text = new("'");
        text.Append(excerpt.HasMoreBefore ? "..." : "");
        Append(text, excerpt.Start);
        if (excerpt.End is not null)
        {
            text.Append("...");
            Append(text, excerpt.End);
        }

        return text.Append(excerpt.HasMoreAfter ? "..." : "").Append('\'').ToString();
    }

    private static void Append(StringBuilder text, ReadOnlySpan<byte> bytes)
    {
        while (!bytes.IsEmpty)
        {
            var isValid = Rune.DecodeFromUtf8(bytes, out var rune, out var length) == OperationStatus.Done;
            text.Append((isValid, rune.Value) switch
            {
                (true, '\n') => "\\n",
                (true, '\r') => "\\r",
                (true, '\t') => "\\t",
                (true, _) when !Rune.IsControl(rune) => rune.ToString(),
                _ => string.Concat(bytes[..length].ToArray().Select(static b => $"\\x{b:X2}")),
            });
            bytes = bytes[length..];
        }
    }

    /// <param name="Valid">The file before the changes.</param>
    /// <param name="Changes">The changes in their order. A position counts in the file as the changes before it left it.</param>
    internal sealed record Note(byte[] Valid, IReadOnlyList<Damage> Changes);

    /// <summary>One change.</summary>
    /// <param name="Kind">What kind it is.</param>
    /// <param name="Text">What it did.</param>
    /// <param name="Before">The place in the file before the change, or <see langword="null"/> if <paramref name="Text"/> says it all.</param>
    /// <param name="After">The same place after it.</param>
    internal sealed record Damage(DamageKind Kind, string Text, Excerpt? Before = null, Excerpt? After = null);

    internal enum DamageKind
    {
        Set,
        CutOff,
        Removed,
        Repeated,
        ValueSet,
        ValueRemoved,
        ValueRepeated,
        Renamed,
    }

    /// <summary>A few bytes from a file.</summary>
    /// <param name="Start">The bytes, or the first ones if there are too many.</param>
    /// <param name="End">The last ones if there are too many.</param>
    /// <param name="HasMoreBefore">Whether the file has bytes before them.</param>
    /// <param name="HasMoreAfter">Whether the file has bytes after them.</param>
    internal sealed record Excerpt(byte[] Start, byte[]? End, bool HasMoreBefore, bool HasMoreAfter)
    {
        /// <summary>How many bytes to show on each side of a change.</summary>
        private const int Margin = 12;

        private const int Longest = 64;

        /// <summary>Copies <paramref name="length"/> bytes at <paramref name="at"/> with some on both sides.</summary>
        internal static Excerpt Of(ReadOnlySpan<byte> file, int at, int length)
        {
            var start = SkipPartOfLetter(file, Math.Max(0, at - Margin), at);
            var end = DropPartOfLetter(file, Math.Min(file.Length, at + length + Margin), at + length);
            var isLong = end - start > Longest;
            return new(
                file[start..(isLong ? DropPartOfLetter(file, start + (Longest / 2), start) : end)].ToArray(),
                isLong ? file[SkipPartOfLetter(file, end - (Longest / 2), end)..end].ToArray() : null,
                start > 0,
                end < file.Length);
        }

        private static int SkipPartOfLetter(ReadOnlySpan<byte> file, int from, int most)
        {
            while (from < most && IsInsideLetter(file, from))
            {
                from++;
            }

            return from;
        }

        private static int DropPartOfLetter(ReadOnlySpan<byte> file, int to, int least)
        {
            while (to > least && to < file.Length && IsInsideLetter(file, to))
            {
                to--;
            }

            return to;
        }

        /// <summary>Whether the byte belongs to a letter that started earlier. A letter outside of ASCII has 2 to 4 bytes.</summary>
        private static bool IsInsideLetter(ReadOnlySpan<byte> file, int at)
        {
            return at > 0 && (file[at] & 0xC0) == 0x80;
        }
    }
}