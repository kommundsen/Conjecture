# How to test damaged files

Code that reads files or uploads must also handle broken ones. One wrong size in a small file can take gigabytes of memory, or start a loop that never ends. Then anyone who can send you a file can stop your server.

Random bytes rarely find such bugs, because a reader rejects them at the first check. `Strategy.DamagedFiles` starts with a valid file and changes a few bytes.

## Damage a valid file

This class writes the number of scores first, and then the scores:

```csharp
public static class ScoreFile
{
    public static byte[] Write(int[] scores)
    {
        using MemoryStream file = new();
        using BinaryWriter writer = new(file);
        writer.Write(scores.Length);
        foreach (var score in scores)
        {
            writer.Write(score);
        }

        return file.ToArray();
    }

    public static int[] Read(byte[] file)
    {
        using BinaryReader reader = new(new MemoryStream(file));
        var scores = new int[reader.ReadInt32()];
        for (var i = 0; i < scores.Length; i++)
        {
            scores[i] = reader.ReadInt32();
        }

        return scores;
    }
}
```

Read damaged files, and catch the exceptions that your code uses to say that a file is broken, and no others:

```csharp
public class ScoreFileTests
{
    private static Strategy<byte[]> DamagedFiles()
    {
        return Strategy.DamagedFiles(ScoreFile.Write([10, 20, 30]));
    }

    [PropertyTest(MaxExamples = 1000, DeadlineMilliseconds = 1000, MemoryLimitMegabytes = 10)]
    public void Read_DamagedFile_SaysSo([FromMethod(nameof(DamagedFiles))] byte[] file)
    {
        try
        {
            ScoreFile.Read(file);
        }
        catch (EndOfStreamException)
        {
        }
    }
}
```

The test finds three failures. These are two of them, shortened:

```text
file = valid file of 16 bytes: byte 2 set to 0x7F
Conjecture.Internal.MemoryLimitException: The example allocated 31.8 MB of memory, more than the limit of 10 MB.

file = valid file of 16 bytes: byte 3 set to 0xFF
System.OverflowException: Arithmetic operation resulted in an overflow.
```

`Read` trusts the number of scores. The fix is to compare it with the size of the file:

```csharp
public static class CheckedScoreFile
{
    public static int[] Read(byte[] file)
    {
        using BinaryReader reader = new(new MemoryStream(file));
        var count = reader.ReadInt32();
        if (count < 0 || count > (file.Length - 4) / 4)
        {
            throw new InvalidDataException($"The file can't have {count} scores.");
        }

        var scores = new int[count];
        for (var i = 0; i < scores.Length; i++)
        {
            scores[i] = reader.ReadInt32();
        }

        return scores;
    }
}
```

The test then also has to catch `InvalidDataException`.

## Use what was read

Many damaged files can still be read. Their wrong values then fail later, in code that trusts them. So don't stop after reading, and also do what your program does with the result. This class shows the best score:

```csharp
public static class Scoreboard
{
    public static string Best(int[] scores)
    {
        return $"Best: {scores.Max()}";
    }
}

public class ScoreboardTests
{
    private static Strategy<byte[]> DamagedFiles()
    {
        return Strategy.DamagedFiles(ScoreFile.Write([10, 20, 30]));
    }

    [PropertyTest(MaxExamples = 1000)]
    public void Best_DamagedFile_StillWorks([FromMethod(nameof(DamagedFiles))] byte[] file)
    {
        int[] scores;
        try
        {
            scores = CheckedScoreFile.Read(file);
        }
        catch (Exception ex) when (ex is EndOfStreamException or InvalidDataException)
        {
            return;
        }

        Scoreboard.Best(scores);
    }
}
```

The reader is right to accept a file without scores, but `Max` throws for it:

```text
file = valid file of 16 bytes: byte 0 set to 0x00
System.InvalidOperationException: Sequence contains no elements
```

Keep the code after reading outside of the `try`. Otherwise the test can hide a failure there that throws the same exception.

## Damage a JSON file

When the valid file is a JSON object or array, three in four damaged files are still valid JSON. A JSON reader rejects nearly all others, so they don't test the code after it. This code adds up an order:

```csharp
public record Line(string Name, decimal Price, int Quantity);

public record Order(int Id, List<Line> Lines);

public static class OrderFile
{
    public static decimal Total(byte[] file)
    {
        var order = JsonSerializer.Deserialize<Order>(file, JsonSerializerOptions.Web)!;
        return order.Lines.Sum(line => line.Price * line.Quantity);
    }
}

public class OrderFileTests
{
    private static Strategy<byte[]> DamagedOrders()
    {
        return Strategy.DamagedFiles("""{"id":17,"lines":[{"name":"Pen","price":10.5,"quantity":2}]}"""u8.ToArray());
    }

    [PropertyTest(MaxExamples = 1000)]
    public void Total_DamagedOrder_SaysSo([FromMethod(nameof(DamagedOrders))] byte[] file)
    {
        try
        {
            OrderFile.Total(file);
        }
        catch (JsonException)
        {
        }
    }
}
```

A failure shows the path of each change:

```text
file = valid file of 60 bytes: $.lines removed
file = valid file of 60 bytes: $ set to null instead of {...}
file = valid file of 60 bytes: $.lines[0] set to null instead of {"name":"Pen","price":10.5,"quantity":2}
```

These are the changes:

- A property or an item is missing or comes twice.
- A value is `null`, has another type, or is an unusual one, such as empty text or a number that is too large for `long`.
- A property has another name. In one of 20 cases it is `"\ud83d"`, half of an emoji. `JsonDocument.Parse` accepts it, but reading the name throws an `InvalidOperationException`, also in `TryGetProperty`. Anyone can send you such a name.

Some wrong results throw nothing. When `price` is missing, `Total` returns 0. `JsonSerializerOptions.Strict` rejects such an order, and also `null` for `lines`, but not `null` as an item of a list.

For code that must only get valid JSON, add `Where` with a check that parses the file.

## Set limits

- `MemoryLimitMegabytes` fails an example that allocates more than that. All memory that .NET allocates for the example counts, on every thread that it starts, also when it is freed again. Start with a hundred times the size of the file, and at least 10 MB.
- `DeadlineMilliseconds` fails an example that takes too long or [never ends](find-crashes-and-hangs.md#when-a-test-never-ends). Choose a generous one, because a build server can be slow.
- `MaxExamples` should be 1000 or more. Reading a small file takes microseconds, and the worst bugs need the right change in the right place. To try even more at night, [set a duration](test-longer-in-ci.md).

## See what was tested

The [summary](see-what-was-tested.md) of a passing test shows the kinds of changes. Conjecture can't know which files your code could still read, because the test catches the exception. Add a label for that:

```csharp
public class ScoreFileSummaryTests
{
    private static Strategy<byte[]> DamagedFiles()
    {
        return Strategy.DamagedFiles(ScoreFile.Write([10, 20, 30]));
    }

    [PropertyTest(MaxExamples = 1000)]
    public void Read_DamagedFile_SaysSo([FromMethod(nameof(DamagedFiles))] byte[] file)
    {
        var isRead = false;
        try
        {
            CheckedScoreFile.Read(file);
            isRead = true;
        }
        catch (Exception ex) when (ex is EndOfStreamException or InvalidDataException)
        {
        }

        Property.Label("still read", isRead);
    }
}
```

```text
Tested 1000 examples.
  file: bytes set 67%, cut off 11%, bytes removed 11%, bytes repeated 11%
  still read: 46%
```

The first line has the shares of all changes. A file can have several.

## Choose good files

- Use small files. In a file of a megabyte, most changes only hit the content. Half of the changes are close to the start or the end, where most formats have their sizes and offsets.
- Use several files, with different features of the format. Save them next to the tests:

  ```csharp
  Strategy<byte[]> invoices = Strategy.DamagedFiles(
      Strategy.ElementOf([.. Directory.GetFiles("Invoices").Select(File.ReadAllBytes)]));
  ```

- Generate them, when your code can also write the format:

  ```csharp
  Strategy<byte[]> scores = Strategy.DamagedFiles(
      Strategy.Arrays(Strategy.Integers<int>()).Select(ScoreFile.Write), maxChanges: 1);
  ```

- Watch out for a checksum. When a reader checks one first, it rejects nearly every damaged file, and the rest of it isn't tested. Turn the check off in the test, or calculate the checksum again with `Select`.

## Test that changes are noticed

A damaged file is never the same as the valid one. So it also tests that a signature or a checksum notices each change:

```csharp
public class SignatureTests
{
    private static readonly byte[] Key = [1, 2, 3, 4];

    [Fact]
    public Task Signature_ChangedMessage_IsWrong()
    {
        var message = "Pay 100 to Ann"u8.ToArray();
        var signature = HMACSHA256.HashData(Key, message);

        return Property.ForAll(
            Strategy.DamagedFiles(message),
            changed => Assert.NotEqual(signature, HMACSHA256.HashData(Key, changed)));
    }
}
```

## See the whole file

When the valid file is text in UTF-8, the message also shows the text around each change. This file isn't valid UTF-8 any more:

```text
file = valid file of 31 bytes: byte 0 set to 0x80, 'name=😀;cit...' became '\x80ame=😀;cit...'
```

A line break shows as `\n`, and a byte that is no text as `\xFF`.

For [changes that keep JSON valid](#damage-a-json-file), it shows the path instead.

The message shows the changes in the order they were made. Each position is in the file as the changes before it left it. To get all the bytes, set `ExportReproduction = true`. Conjecture then [writes a test](export-repros.md) with the smallest failing file as an array.

## See also

- [How to test a checker with almost valid values](test-with-almost-valid-values.md), for your own types instead of files
- [How to find the input that crashes or hangs a test](find-crashes-and-hangs.md)
- [How to test parsers for Span&lt;byte&gt;](test-span-parsers.md)
- [How to test code for slowness](test-for-slowness.md)
- [Reference: Settings](../reference/settings.md)
