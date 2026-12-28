// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Makes a few changes to a valid file, of the kinds that break a reader: wrong sizes and offsets, missing and repeated parts.</summary>
internal sealed class DamagedFileStrategy(Strategy<byte[]> validFiles, int maxChanges) : Strategy<byte[]>
{
    private const int LongestRemoval = 16;
    private const int LongestRepeat = 64;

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
        var countNode = data.NodeCount;
        List<string> changes = [];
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

            changes.Add(Apply(data, file));
            data.EndElement(starts, i);
        }

        data.EndCollection(starts, count);

        // Such as a byte that was set to the value that it had. A test may need a file that differs from the valid one.
        if (file.Count == valid.Length && valid.AsSpan().SequenceEqual(file.ToArray()))
        {
            file[0] ^= 1;
            changes = [$"byte 0 set to 0x{file[0]:X2}"];
        }

        // Not a collection expression, which returns the same array for all empty files. Each one needs its own note.
        var damaged = new byte[file.Count];
        file.CopyTo(damaged);
        DamageNotes.Add(damaged, new(valid.Length, changes));
        return damaged;
    }

    private static string Apply(ConjectureData data, List<byte> file)
    {
        var change = (Change)data.NextInteger(0, (ulong)Change.Repeat);
        var at = DrawPosition(data, file.Count);
        switch (change)
        {
            case Change.AddToByte:
                file[at] += data.NextInteger(0, 1) == 0 ? (byte)1 : (byte)0xFF;
                return $"byte {at} set to 0x{file[at]:X2}";
            case Change.FlipBit:
                file[at] ^= (byte)(1 << (int)data.NextInteger(0, 7));
                return $"byte {at} set to 0x{file[at]:X2}";
            case Change.SetShort:
                return SetNumber(data, file, at, ShortEdges);
            case Change.SetInt:
                return SetNumber(data, file, at, IntEdges);
            case Change.SetLong:
                return SetNumber(data, file, at, LongEdges);
            case Change.CutOff:
                file.RemoveRange(at, file.Count - at);
                return $"cut off after {Amount.Of(at, "byte")}";
            case Change.Remove:
                var removed = (int)data.NextInteger(1, (ulong)Math.Min(LongestRemoval, file.Count - at));
                file.RemoveRange(at, removed);
                return $"{Amount.Of(removed, "byte")} removed at {at}";
            case Change.Repeat:
                var repeated = (int)data.NextInteger(1, (ulong)Math.Min(LongestRepeat, file.Count - at));
                file.InsertRange(at, file.GetRange(at, repeated));
                return $"{Amount.Of(repeated, "byte")} at {at} repeated";
            default:
                file[at] = ByteEdges[data.NextInteger(0, (ulong)ByteEdges.Length - 1)];
                return $"byte {at} set to 0x{file[at]:X2}";
        }
    }

    /// <summary>
    /// Half of the changes are near the start or the end, because a large file has its sizes and offsets there, and random places would
    /// nearly all be in the content.
    /// </summary>
    private static int DrawPosition(ConjectureData data, int length)
    {
        ulong? chosen = null;
        if (data.Random is { } random && random.Below(2) == 0)
        {
            var near = random.Below(1 << random.Below(BitOperations.Log2((uint)length) + 1));
            chosen = (ulong)(random.Below(2) == 0 ? near : length - 1 - near);
        }

        return (int)data.NextInteger(0, (ulong)length - 1, chosen);
    }

    private static string SetNumber<T>(ConjectureData data, List<byte> file, int at, T[] edges) where T : IBinaryInteger<T>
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

        var length = Math.Min(bytes.Length, file.Count - at);
        for (var i = 0; i < length; i++)
        {
            file[at + i] = bytes[i];
        }

        return length == 1
            ? $"byte {at} set to 0x{bytes[0]:X2}"
            : $"bytes {at} to {at + length - 1} set to {string.Join(' ', bytes.Take(length).Select(static b => $"{b:X2}"))}";
    }
}