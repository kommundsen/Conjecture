# How to test parsers for `Span<byte>`

A parser for a binary format gets input that you don't control. Test that it reads what your writer writes, and that it rejects everything else without reading past the end.

The examples use a small message: a type of one byte, a length of two bytes, and the content.

```csharp
public readonly record struct Frame(byte Type, byte[] Content)
{
    public const int HeaderSize = 3;

    public byte[] ToBytes()
    {
        var bytes = new byte[HeaderSize + Content.Length];
        bytes[0] = Type;
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(1), (ushort)Content.Length);
        Content.CopyTo(bytes, HeaderSize);
        return bytes;
    }

    public static bool TryParse(ReadOnlySpan<byte> bytes, out Frame frame, out int bytesRead)
    {
        frame = default;
        bytesRead = 0;
        if (bytes.Length < HeaderSize)
        {
            return false;
        }

        var length = BinaryPrimitives.ReadUInt16BigEndian(bytes[1..]);
        if (bytes.Length - HeaderSize < length)
        {
            return false;
        }

        frame = new(bytes[0], bytes.Slice(HeaderSize, length).ToArray());
        bytesRead = HeaderSize + length;
        return true;
    }
}
```

## Test valid input

```csharp
public class FrameTests
{
    [PropertyTest]
    public void TryParse_ReadsWhatToBytesWrites(byte type, byte[] content, byte[] rest)
    {
        byte[] bytes = [.. new Frame(type, content).ToBytes(), .. rest];

        Assert.True(Frame.TryParse(bytes, out var frame, out var bytesRead));
        Assert.Equal(type, frame.Type);
        Assert.Equal(content, frame.Content);
        Assert.Equal(bytes.Length - rest.Length, bytesRead);
    }
}
```

`rest` stands for the start of the next message. It finds parsers that take everything in the buffer.

## Test input that is cut off

Data from a network arrives in pieces. Cut a valid message anywhere, and the parser should ask for more:

```csharp
public class PartialFrameTests
{
    [PropertyTest]
    public void TryParse_AnyPartOfAFrame_ReturnsFalse(byte type, byte[] content)
    {
        var bytes = new Frame(type, content).ToBytes();

        for (var length = 0; length < bytes.Length; length++)
        {
            Assert.False(Frame.TryParse(bytes.AsSpan(0, length), out _, out _));
        }
    }
}
```

## Test input that is wrong

Random bytes are rarely close to a valid message, so most of them test only the first check. Start from a valid message and break it too:

```csharp
public class BrokenFrameTests
{
    private static readonly Strategy<byte[]> Bytes = Strategy.Arrays(Strategy.Integers<byte>(), maxSize: 32);

    private static readonly Strategy<byte[]> BrokenFrames = Strategy.Compose(context =>
    {
        var bytes = new Frame(context.Generate(Strategy.Integers<byte>()), context.Generate(Bytes)).ToBytes();
        bytes[context.Generate(Strategy.Integers(0, bytes.Length - 1))] = context.Generate(Strategy.Integers<byte>());
        return bytes;
    });

    [Fact]
    public Task TryParse_BrokenInput_NeverThrowsOrReadsTooFar()
    {
        return Property.ForAll(Strategy.OneOf(Bytes, BrokenFrames), bytes =>
        {
            var isValid = Frame.TryParse(bytes, out var frame, out var bytesRead);

            Assert.InRange(bytesRead, 0, bytes.Length);
            if (isValid)
            {
                Assert.Equal(bytes[..bytesRead], frame.ToBytes());
            }
        });
    }
}
```

An exception fails the test, so a parser that forgets to check the length is found by itself. If your parser reports bad input with an exception, catch that type in the test, and only that type.

A `Span<byte>` checks its limits. Code that uses `Unsafe` or pointers doesn't, and can read past the end without an exception. This test then only finds a problem if the result is wrong.
