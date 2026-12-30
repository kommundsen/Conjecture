// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Conjecture.Internal;

namespace Conjecture.Tests;

public sealed class DamagedFileStrategyTests
{
    private static readonly byte[] Valid = [.. Enumerable.Range(0, 200).Select(static i => (byte)i)];
    private const string Order = """{"id":17,"paid":false,"lines":[{"sku":"A-1","quantity":2,"unit price":10.5},{"sku":"B-2","quantity":1,"unit price":3}]}""";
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
    public async Task DamagedFiles_OfText_ShowsTheTextAroundTheChange()
    {
        var valid = Encoding.UTF8.GetBytes("""id=17;name="\ud83d\ude00";city="Tromsø";zip=9000""");
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            Strategy.DamagedFiles(valid), file => Assert.False(file.Length == valid.Length - 7), Settings with { Seed = 1 }));

        Assert.Matches(@"value = valid file of \d+ bytes: 7 bytes removed at \d+, '[^\n]+' became '[^\n]+'\r?\n", failure.Message);
    }

    [Theory]
    [InlineData("abc", 1, 1, "'a\\xFFc'")]
    [InlineData("a\n\tc", 3, 1, "'a\\n\\t\\xFF'")]
    [InlineData("øøøøøøøøøøøøøøøøø", 16, 1, "'...øøøøøø\\xFF\\xB8øøøøø...'")]
    [InlineData("aøøøøøøøøøøøøøøøø", 17, 1, "'...øøøøøø\\xFF\\xB8øøøøø...'")]
    [InlineData("0123456789", 0, 0, "'0123456789'")]
    public void Describe_ShowsWholeLettersAndDamagedBytes(string text, int at, int length, string expected)
    {
        var valid = Encoding.UTF8.GetBytes(text);
        byte[] damaged = [.. valid];
        damaged.AsSpan(at, length).Fill(0xFF);
        var before = DamageNotes.Excerpt.Of(valid, at, length);

        DamageNotes.Add(damaged, new(valid, [new(DamageNotes.DamageKind.Set, "change", before, DamageNotes.Excerpt.Of(damaged, at, length))]));

        Assert.EndsWith($" became {expected}", ValueDisplay.Format(damaged));
    }

    [Fact]
    public void Describe_LongPart_LeavesOutItsMiddle()
    {
        var valid = Encoding.UTF8.GetBytes(new string('a', 100) + new string('b', 100));
        byte[] damaged = [.. valid[..50]];

        DamageNotes.Add(damaged, new(valid,
            [new(DamageNotes.DamageKind.CutOff, "cut off after 50 bytes", DamageNotes.Excerpt.Of(valid, 50, 150), DamageNotes.Excerpt.Of(damaged, 50, 0))]));

        Assert.Equal(
            $"valid file of 200 bytes: cut off after 50 bytes, '...{new string('a', 32)}...{new string('b', 32)}' became '...{new string('a', 12)}'",
            ValueDisplay.Format(damaged));
    }

    [Fact]
    public async Task DamagedFiles_Summary_ShowsTheKindsOfDamage()
    {
        RecordingLogger logger = new();

        await Property.ForAll(Strategy.DamagedFiles(Valid), static _ => { }, Settings with { Logger = logger });

        Assert.Contains(logger.Messages, static message => Regex.IsMatch(
            message, @"value: bytes set \d+%, cut off \d+%, bytes removed \d+%, bytes repeated \d+%$"));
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

    [Fact]
    public void DamagedFiles_OfJson_MostlyKeepsItValid()
    {
        var files = Strategy.DamagedFiles(Encoding.UTF8.GetBytes(Order)).WithSeed(1).Sample(1000);

        Assert.InRange(files.Count(IsJson), 700, 850);
    }

    [Theory]
    [InlineData("\uFEFF{\"a\": [1, 2], \"b\": {}}")]
    [InlineData("{ /* one */ \"a\": 1, // two\n \"b\": [ 1, 2, ], }")]
    [InlineData("""[[1,],]""")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("""{"a\"b":{"":[{"x":null},true,"\\"]}}""")]
    [InlineData("""{": $":null}""")]
    public void DamagedFiles_OfUnusualJson_KeepsItValid(string json)
    {
        var files = Strategy.DamagedFiles(Strategy.Constant(Encoding.UTF8.GetBytes(json)), maxChanges: 5).WithSeed(1).Sample(500);

        Assert.All(files.Where(HasJsonChange), static file => Assert.True(IsJson(file), Encoding.UTF8.GetString(file)));
        Assert.True(files.Count(IsJson) > 300);
    }

    [Fact]
    public async Task DamagedFiles_OfAnyJson_KeepsItValid()
    {
        var valid = JsonStrategies.ObjectNodes().Select(static json => Encoding.UTF8.GetBytes(json.ToJsonString()));

        await Property.ForAll(
            Strategy.DamagedFiles(valid),
            static file => Assert.True(IsJson(file) || !HasJsonChange(file)),
            Settings);
    }

    [Theory]
    [InlineData("\"quantity\":2", "$.lines[0].quantity removed")]
    [InlineData("\"id\":17", "$.id removed")]
    [InlineData("\"sku\":\"B-2\"", "$.lines[1].sku removed")]
    public async Task DamagedFiles_OfJson_ShowsWhatIsMissing(string part, string expected)
    {
        var valid = Encoding.UTF8.GetBytes(Order);

        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            Strategy.DamagedFiles(valid),
            file => Assert.False(IsJson(file) && Encoding.UTF8.GetString(file) is var text && !text.Contains(part) && text.Length > valid.Length - 20),
            Settings with { Seed = 2 }));

        Assert.Contains($"value = valid file of {valid.Length} bytes: {expected}\n", failure.Message.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task DamagedFiles_OfJson_ShowsOnlyTheChangeThatIsNeeded()
    {
        var valid = Encoding.UTF8.GetBytes(Order);
        List<string> notNeeded = [];

        for (var seed = 1UL; seed <= 50; seed++)
        {
            var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                Strategy.DamagedFiles(valid),
                static file => Assert.False(IsJson(file) && JsonNode.Parse(file) is JsonObject order && order["lines"] is JsonArray lines
                    && lines.Count == 2 && lines[1] is JsonObject line && !line.ContainsKey("quantity")),
                Settings with { Seed = seed, MaxExamples = 5000, ReportMultipleBugs = false, ExplainFailures = false }));
            if (failure.Message.Split('\n')[1] is var value && value.Contains(", then ", StringComparison.Ordinal))
            {
                notNeeded.Add(value);
            }
        }

        // Seldom, no single step gets rid of a change.
        Assert.InRange(notNeeded.Count, 0, 1);
    }

    [Theory]
    [InlineData("""
        "price":true
        """)]
    [InlineData("""
        "lines":\[[^,]+,[^,]+,[^,]+\]
        """)]
    [InlineData("""
        "price":"x"
        """)]
    [InlineData("""
        "idx":
        """)]
    [InlineData("""
        ^\{"id":17,"lines":\[\{"price":"x"\}
        """)]
    [InlineData("""
        ^\{"id":17,"lines":\[[^,]+,\{"price":"x"\}
        """)]
    public async Task DamagedFiles_OfJson_WithARelatedChange_ShowsOnlyTheOneThatIsNeeded(string failing)
    {
        var valid = Encoding.UTF8.GetBytes("""{"id":17,"lines":[{"price":3},{"price":4}]}""");
        List<string> notNeeded = [];

        for (var seed = 1UL; seed <= 100; seed++)
        {
            var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                Strategy.DamagedFiles(valid),
                file => Assert.False(IsJson(file) && Regex.IsMatch(Encoding.UTF8.GetString(file), failing)),
                Settings with { Seed = seed, MaxExamples = 5000, ReportMultipleBugs = false, ExplainFailures = false }));
            if (failure.Message.Split('\n')[1] is var value && value.Contains(", then ", StringComparison.Ordinal))
            {
                notNeeded.Add(value);
            }
        }

        Assert.Empty(notNeeded);
    }

    [Fact]
    public async Task DamagedFiles_AfterRemovedBytes_ShowsOnlyTheChangeThatIsNeeded()
    {
        List<string> notNeeded = [];

        for (var seed = 1UL; seed <= 50; seed++)
        {
            var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                Strategy.DamagedFiles(Valid),
                static file => Assert.False(file.AsSpan().IndexOf(Valid.AsSpan(60, 3)) is >= 0 and var at && at + 3 < file.Length && file[at + 3] != 63),
                Settings with { Seed = seed, MaxExamples = 5000, ReportMultipleBugs = false, ExplainFailures = false }));
            if (failure.Message.Split('\n')[1] is var value && value.Contains(", then ", StringComparison.Ordinal))
            {
                notNeeded.Add(value);
            }
        }

        Assert.InRange(notNeeded.Count, 0, 1);
    }

    [Fact]
    public void DamagedPlaces_KeepTheirNumbers()
    {
        // 0 to 9, without 2 to 4, and then 0 and 1 again after 1.
        DamagedPlaces places = new(10);
        places.Add(new(2, 3, 0));
        places.Add(new(2, 0, 2));

        Assert.Equal(12, places.Count);
        Assert.Equal([0, 1, 1, 1, 1, 4, 5, 6, 7, 8, 2, 3], Enumerable.Range(0, 12).Select(places.Find));
        Assert.Equal([2, 3, 4], Enumerable.Range(0, 12).Where(places.IsGone));
    }

    [Fact]
    public void DamagedFiles_OfJson_MakesEachKindOfChange()
    {
        var changes = Strategy.DamagedFiles(Strategy.Constant(Encoding.UTF8.GetBytes(Order)), maxChanges: 1).WithSeed(1).Sample(3000)
            .Select(static file => ValueDisplay.Format(file).Split(": ", 2)[1])
            .ToHashSet();

        foreach (var change in new[]
        {
            "$ set to null instead of {...}",
            "$.id set to null instead of 17",
            "$.id set to \"17\" instead of 17",
            "$.id set to 1e400 instead of 17",
            "$.id repeated",
            "$.id renamed to \"idx\"",
            "$.id renamed to \"\\ud83d\"",
            "$.lines set to [] instead of [...]",
            "$.lines[1] repeated",
            "$.lines[0]['unit price'] set to -1 instead of 10.5",
            "$.paid set to true instead of false",
        })
        {
            Assert.Contains(change, changes);
        }
    }

    [Fact]
    public void DamagedFiles_OfJson_RarelyMakesAnUnreadableName()
    {
        var names = Strategy.DamagedFiles(Strategy.Constant(Encoding.UTF8.GetBytes(Order)), maxChanges: 1).WithSeed(1).Sample(5000)
            .Select(static file => ValueDisplay.Format(file))
            .Where(static change => change.Contains(" renamed to ", StringComparison.Ordinal))
            .ToList();

        Assert.True(names.Count > 100, $"{names.Count}");
        Assert.InRange(names.Count(static change => change.EndsWith("\"\\ud83d\"", StringComparison.Ordinal)), 1, names.Count / 10);
    }

    [Fact]
    public async Task DamagedFiles_OfJson_SummaryShowsTheKindsOfDamage()
    {
        RecordingLogger logger = new();

        await Property.ForAll(Strategy.DamagedFiles(Encoding.UTF8.GetBytes(Order)), static _ => { }, Settings with { Logger = logger });

        Assert.Contains(logger.Messages, static message => message.Contains("JSON values set ", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("17")]
    [InlineData("\"text\"")]
    [InlineData("[a]\nb=1")]
    [InlineData("{\"a\":1} {\"a\":2}")]
    public void DamagedFiles_OfOtherText_ChangesItsBytes(string text)
    {
        var changes = Strategy.DamagedFiles(Encoding.UTF8.GetBytes(text)).WithSeed(1).Sample(200).Select(ValueDisplay.Format);

        Assert.DoesNotContain(changes, static change => change.Contains(": $", StringComparison.Ordinal));
    }

    /// <summary>Whether the changes are to JSON values, which start with a path. Other changes can show the same characters from the file.</summary>
    private static bool HasJsonChange(byte[] file)
    {
        return ValueDisplay.Format(file).Split(": ", 2)[1].StartsWith('$');
    }

    private static bool IsJson(byte[] file)
    {
        return JsonDamage.Find(file) is not null;
    }
}