// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class BufferRandomTests
{
    [Fact]
    public void NextBytes_ReturnsTheBufferInOrder()
    {
        BufferRandom random = new([1, 2, 3, 4, 5, 6]);

        Assert.Equal([1, 2, 3, 4], Next(random, 4));
        Assert.Equal([5, 6], Next(random, 2));
    }

    [Fact]
    public void NextBytes_AfterTheEnd_FillsUpWithZeros()
    {
        BufferRandom random = new([1, 2, 3]);

        Assert.Equal([1, 2], Next(random, 2));
        Assert.Equal([3, 0, 0, 0], Next(random, 4));
        Assert.Equal([0, 0], Next(random, 2));
    }

    [Fact]
    public void Split_StartsFromTheBeginning()
    {
        BufferRandom random = new([1, 2, 3]);
        Next(random, 2);

        random.Split().NextBytes(new byte[1]);

        Assert.Equal([3], Next(random, 1));
    }

    [Fact]
    public void FromBuffer_NextInteger_ComesFromTheBytes()
    {
        // The bytes are the number 6.
        var data = ConjectureData.FromBuffer([6, 0, 0, 0, 0, 0, 0, 0]);

        Assert.Equal(6UL, data.NextInteger(min: 0, max: 9));
        Assert.Equal(Status.Valid, data.Status);
    }

    [Fact]
    public void FromBuffer_AfterTheEnd_StaysValid()
    {
        var data = ConjectureData.FromBuffer([1]);

        data.NextInteger(0, 9);
        data.NextInteger(0, 9);

        Assert.Equal(Status.Valid, data.Status);
    }

    private static byte[] Next(BufferRandom random, int length)
    {
        var bytes = new byte[length];
        random.NextBytes(bytes);
        return bytes;
    }
}
