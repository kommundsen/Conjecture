// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

namespace Conjecture.Internal;

/// <summary>Remembers what was changed in a damaged file, because nobody finds that in a list of its bytes.</summary>
internal static class DamageNotes
{
    private static readonly ConditionalWeakTable<byte[], Note> Notes = [];

    internal static void Add(byte[] damaged, Note note)
    {
        Notes.Add(damaged, note);
    }

    /// <summary>What to show for <paramref name="value"/>, or <see langword="null"/> if it is no damaged file.</summary>
    internal static string? Describe(byte[] value)
    {
        return Notes.TryGetValue(value, out var note)
            ? $"valid file of {Amount.Of(note.ValidLength, "byte")}: {string.Join(", then ", note.Changes)}"
            : null;
    }

    /// <param name="ValidLength">The size of the file before the changes.</param>
    /// <param name="Changes">The changes in their order. A position counts in the file as the changes before it left it.</param>
    internal sealed record Note(int ValidLength, IReadOnlyList<string> Changes);
}