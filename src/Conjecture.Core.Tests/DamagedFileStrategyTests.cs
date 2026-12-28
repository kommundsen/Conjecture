// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Tests;

public sealed class DamagedFileStrategyTests
{
    private static readonly byte[] Valid = [.. Enumerable.Range(0, 200).Select(static i => (byte)i)];
    private static readonly ConjectureSettings Settings = new() { SaveExamples = false, MaxExamples = 500 };

    [Fact]
    public async Task DamagedFiles_NeverReturnsTheValidFile()
    {
        byte[] valid = [0, 0, 1];

        await Property.ForAll(Strategy.DamagedFiles(valid), file => Assert.False(file.SequenceEqual(valid)), Settings);
    }

    [Fact]
    public async Task DamagedFiles_LeavesTheValidFileAsItIs()
    {
        byte[] valid = [.. Valid];

        await Property.ForAll(Strategy.DamagedFiles(valid), static _ => { }, Settings);

        Assert.Equal(Valid, valid);
    }

    [Fact]
    public void DamagedFiles_MakesEachKindOfChange()
    {
        var files = Strategy.DamagedFiles(Strategy.Constant(Valid), maxChanges: 1).WithSeed(1).Sample(500);
        var changes = files.Select(ValueDisplay.Format).ToList();

        Assert.All(changes, static change => Assert.StartsWith("valid file of 200 bytes: ", change));
        foreach (var part in new[] { "byte 199 set to 0x", " to 3 set to ", "set to FF FF FF 7F", "set to 7F FF FF FF", "cut off after ", "removed at ", "repeated" })
        {
            Assert.Contains(changes, change => change.Contains(part, StringComparison.Ordinal));
        }

        Assert.Contains(files, static file => file.Length == 0);
    }

    [Fact]
    public void DamagedFiles_OfALargeFile_OftenChangesItsStartAndItsEnd()
    {
        var valid = new byte[1_000_000];

        var places = Strategy.DamagedFiles(Strategy.Constant(valid), maxChanges: 1).WithSeed(1).Sample(500)
            .Select(static file => Array.FindIndex(file, static b => b != 0))
            .Where(static place => place >= 0)
            .ToList();

        Assert.True(places.Count(static place => place < 100) > 20);
        Assert.True(places.Count(static place => place > 999_900) > 20);
        Assert.True(places.Count(static place => place is > 10_000 and < 990_000) > 20);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task DamagedFiles_FindsASizeThatIsNotChecked_AndShowsTheOneChange(ulong seed)
    {
        // The number of bytes that follow, and then those.
        byte[] valid = [3, 10, 20, 30];

        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            Strategy.DamagedFiles(Strategy.Constant(valid), maxChanges: 10), static file => Assert.False(file is [0xFF, ..]), Settings with { Seed = seed }));

        Assert.Matches(@"value = valid file of 4 bytes: bytes? 0 (to \d )?set to (0x)?FF[^,]*\n", failure.Message);
    }

    [Fact]
    public async Task DamagedFiles_OfSeveralValidFiles_DamagesEachOfThem()
    {
        byte[] small = [1, 2, 3];
        HashSet<bool> seen = [];

        await Property.ForAll(
            Strategy.DamagedFiles(Strategy.ElementOf([small, Valid])), file => { seen.Add(ValueDisplay.Format(file).StartsWith("valid file of 3 bytes", StringComparison.Ordinal)); }, Settings);

        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void DamagedFiles_SameSeed_MakesTheSameFiles()
    {
        var first = Strategy.DamagedFiles(Valid).WithSeed(7).Sample(50);
        var second = Strategy.DamagedFiles(Valid).WithSeed(7).Sample(50);

        Assert.Equal(first, second);
    }

    [Fact]
    public void DamagedFiles_WrongArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(static () => Strategy.DamagedFiles((byte[])null!));
        Assert.Throws<ArgumentNullException>(static () => Strategy.DamagedFiles((Strategy<byte[]>)null!));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Strategy.DamagedFiles([]));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Strategy.DamagedFiles(Strategy.Constant(Valid), maxChanges: 0));
        Assert.Throws<ArgumentException>(static () => Strategy.DamagedFiles(Strategy.Constant(Array.Empty<byte>())).WithSeed(1).Sample());
    }
}