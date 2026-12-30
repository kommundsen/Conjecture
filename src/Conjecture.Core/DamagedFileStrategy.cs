// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

using Conjecture.Internal;

namespace Conjecture;

/// <summary>
/// Makes a few changes to a valid file, of the kinds that break a reader: wrong sizes and offsets, missing and repeated parts.
/// Most changes to a JSON file keep it valid JSON, because a JSON reader finds nearly all others before the code under test sees them.
/// </summary>
internal sealed class DamagedFileStrategy(Strategy<byte[]> validFiles, int maxChanges) : Strategy<byte[]>
{
    private const int LongestRemoval = 16;
    private const int LongestRepeat = 64;

    // One in this many damaged JSON files gets changes to its bytes.
    private const int BytesRarity = 4;

    // How often to look for a place that an earlier change didn't remove.
    private const int MostTries = 32;

    // Zero, one and the values right around where a size, a count or an offset gets too large for its type.
    private static readonly byte[] ByteEdges = [0, 1, 0x7F, 0x80, 0xFE, 0xFF];
    private static readonly ushort[] ShortEdges = [0, 1, 0x7FFF, 0x8000, 0xFFFE, 0xFFFF];
    private static readonly uint[] IntEdges = [0, 1, 0xFFFF, 0x10000, 100_000_000, 0x7FFFFFF0, 0x7FFFFFFF, 0x80000000, 0xFFFFFFFE, 0xFFFFFFFF];
    private static readonly ulong[] LongEdges = [0, 1, 0x7FFFFFFF, 0xFFFFFFFF, 0x100000000, long.MaxValue, 1UL << 63, ulong.MaxValue];

    // The first ones are the simplest to understand, so the shrinker gets there.
    private enum Change
    {
        SetByte,
        AddToByte,
        FlipBit,
        SetShort,
        SetInt,
        SetLong,
        CutOff,
        Remove,
        Repeat,
    }

    internal override byte[] Generate(ConjectureData data)
    {
        var valid = data.DrawPart(validFiles);
        if (valid.Length == 0)
        {
            throw new ArgumentException("An empty file can't be damaged.", nameof(validFiles));
        }

        List<byte> file = [.. valid];
        var jsonPlaces = JsonDamage.FindInObjectOrArray(valid) is { } values && data.NextInteger(0, BytesRarity - 1) != BytesRarity - 1
            ? new DamagedValues(values)
            : null;
        var countNode = data.NodeCount;
        List<DamageNotes.Damage> changes = [];
        DamagedPlaces places = new(valid.Length);
        FileEdit? lastEdit = null;
        var count = (int)data.NextInteger(1, (ulong)maxChanges);
        var starts = data.StartCollection(count);
        for (var i = 0; i < count; i++)
        {
            if (file.Count == 0)
            {
                // Nothing is left to change.
                count = i;
                data.ReplaceInteger(countNode, (ulong)count);
                break;
            }

            changes.Add(jsonPlaces is null ? Apply(data, file, places) : ApplyToJson(data, file, jsonPlaces, ref lastEdit));
            data.EndElement(starts, i);
        }

        if (starts is not null && jsonPlaces is not null && lastEdit is { } last)
        {
            jsonPlaces.Add(last, JsonDamage.Find(CollectionsMarshal.AsSpan(file))!);
        }

        data.EndCollection(starts, count, jsonPlaces?.FindChosen());

        // Such as a byte that was set to the value that it had. A test may need a file that differs from the valid one.
        if (file.Count == valid.Length && valid.AsSpan().SequenceEqual(CollectionsMarshal.AsSpan(file)))
        {
            changes = [SetBytes(file, 0, [(byte)(file[0] ^ 1)])];
        }

        // Not a collection expression, which returns the same array for all empty files. Each one needs its own note.
        var damaged = new byte[file.Count];
        file.CopyTo(damaged);
        DamageNotes.Add(damaged, new(valid, changes));
        return damaged;
    }

    private static DamageNotes.Damage ApplyToJson(ConjectureData data, List<byte> file, DamagedValues places, ref FileEdit? lastEdit)
    {
        var bytes = CollectionsMarshal.AsSpan(file);
        if (lastEdit is { } edit)
        {
            places.Add(edit, JsonDamage.Find(bytes)!);
        }

        var change = JsonDamage.Draw(data, bytes, places.Current, places.Choose(DrawPlace(data, places.Count, places.IsGone)));
        var text = Encoding.UTF8.GetBytes(change.Text);
        file.RemoveRange(change.From, change.To - change.From);
        file.InsertRange(change.From, text);
        lastEdit = new(change.From, change.To - change.From, text.Length);
        return new(change.Kind, change.Description);
    }

    private static DamageNotes.Damage Apply(ConjectureData data, List<byte> file, DamagedPlaces places)
    {
        var change = (Change)data.NextInteger(0, (ulong)Change.Repeat);
        var at = places.Find(DrawPlace(data, places.Count, places.IsGone));
        switch (change)
        {
            case Change.AddToByte:
                return SetBytes(file, at, [(byte)(file[at] + (data.NextInteger(0, 1) == 0 ? 1 : 0xFF))]);
            case Change.FlipBit:
                return SetBytes(file, at, [(byte)(file[at] ^ (1 << (int)data.NextInteger(0, 7)))]);
            case Change.SetShort:
                return SetNumber(data, file, at, ShortEdges);
            case Change.SetInt:
                return SetNumber(data, file, at, IntEdges);
            case Change.SetLong:
                return SetNumber(data, file, at, LongEdges);
            case Change.CutOff:
                places.Add(new(at, file.Count - at, 0));
                return Replace(file, at, file.Count - at, [], DamageNotes.DamageKind.CutOff, $"cut off after {Amount.Of(at, "byte")}");
            case Change.Remove:
                var removed = (int)data.NextInteger(1, (ulong)Math.Min(LongestRemoval, file.Count - at));
                places.Add(new(at, removed, 0));
                return Replace(file, at, removed, [], DamageNotes.DamageKind.Removed, $"{Amount.Of(removed, "byte")} removed at {at}");
            case Change.Repeat:
                var repeated = file.GetRange(at, (int)data.NextInteger(1, (ulong)Math.Min(LongestRepeat, file.Count - at)));
                places.Add(new(at + repeated.Count, 0, repeated.Count));
                return Replace(
                    file, at, repeated.Count, [.. repeated, .. repeated], DamageNotes.DamageKind.Repeated, $"{Amount.Of(repeated.Count, "byte")} at {at} repeated");
            default:
                return SetBytes(file, at, [ByteEdges[data.NextInteger(0, (ulong)ByteEdges.Length - 1)]]);
        }
    }

    private static DamageNotes.Damage SetBytes(List<byte> file, int at, byte[] bytes)
    {
        return Replace(file, at, bytes.Length, bytes, DamageNotes.DamageKind.Set, bytes.Length == 1
            ? $"byte {at} set to 0x{bytes[0]:X2}"
            : $"bytes {at} to {at + bytes.Length - 1} set to {string.Join(' ', bytes.Select(static b => $"{b:X2}"))}");
    }

    private static DamageNotes.Damage Replace(List<byte> file, int at, int length, byte[] bytes, DamageNotes.DamageKind kind, string text)
    {
        var before = DamageNotes.Excerpt.Of(CollectionsMarshal.AsSpan(file), at, length);
        if (length == bytes.Length)
        {
            bytes.CopyTo(CollectionsMarshal.AsSpan(file)[at..]);
        }
        else
        {
            file.RemoveRange(at, length);
            file.InsertRange(at, bytes);
        }

        return new(kind, text, before, DamageNotes.Excerpt.Of(CollectionsMarshal.AsSpan(file), at, bytes.Length));
    }

    /// <summary>
    /// Half of the changes are near the start or the end, because a large file has its sizes and offsets there, and random places would
    /// nearly all be in the content.
    /// </summary>
    private static int DrawPlace(ConjectureData data, int count, Func<int, bool> isGone)
    {
        if (data.Random is not { } random)
        {
            return (int)data.NextInteger(0, (ulong)count - 1);
        }

        var place = random.Below(count);
        if (random.Below(2) == 0)
        {
            var near = random.Below(1 << random.Below(BitOperations.Log2((uint)count) + 1));
            place = random.Below(2) == 0 ? near : count - 1 - near;
        }

        for (var i = 0; i < MostTries && isGone(place); i++)
        {
            place = random.Below(count);
        }

        return (int)data.NextInteger(0, (ulong)count - 1, (ulong)place);
    }

    private static DamageNotes.Damage SetNumber<T>(ConjectureData data, List<byte> file, int at, T[] edges) where T : IBinaryInteger<T>
    {
        var value = edges[data.NextInteger(0, (ulong)edges.Length - 1)];
        var bytes = new byte[value.GetByteCount()];
        if (data.NextInteger(0, 1) == 0)
        {
            value.WriteLittleEndian(bytes);
        }
        else
        {
            value.WriteBigEndian(bytes);
        }

        // A number at the end of the file is cut off, because the size stays the same.
        return SetBytes(file, at, bytes[..Math.Min(bytes.Length, file.Count - at)]);
    }
}