// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Each read, write, flush and new length can fail.</summary>
internal sealed class FaultyStream(Stream inner, Faults faults, FaultyObjects objects) : Stream
{
    internal Stream Inner => inner;

    public override bool CanRead => inner.CanRead;

    public override bool CanSeek => inner.CanSeek;

    public override bool CanWrite => inner.CanWrite;

    public override bool CanTimeout => inner.CanTimeout;

    public override int ReadTimeout { get => inner.ReadTimeout; set => inner.ReadTimeout = value; }

    public override int WriteTimeout { get => inner.WriteTimeout; set => inner.WriteTimeout = value; }

    public override long Length => inner.Length;

    public override long Position { get => inner.Position; set => inner.Position = value; }

    public override long Seek(long offset, SeekOrigin origin)
    {
        return inner.Seek(offset, origin);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        var isLate = faults.Before("Stream.Read");
        var count = inner.Read(buffer);
        Finish(isLate);
        return count;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var isLate = faults.Before("Stream.ReadAsync");
        var count = await inner.ReadAsync(buffer, cancellationToken);
        Finish(isLate);
        return count;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        Write(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        var isLate = faults.Before("Stream.Write");
        inner.Write(buffer);
        Finish(isLate);
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ValidateBufferArguments(buffer, offset, count);
        return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var isLate = faults.Before("Stream.WriteAsync");
        await inner.WriteAsync(buffer, cancellationToken);
        Finish(isLate);
    }

    public override void Flush()
    {
        var isLate = faults.Before("Stream.Flush");
        inner.Flush();
        Finish(isLate);
    }

    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        var isLate = faults.Before("Stream.FlushAsync");
        await inner.FlushAsync(cancellationToken);
        Finish(isLate);
    }

    public override void SetLength(long value)
    {
        var isLate = faults.Before("Stream.SetLength");
        inner.SetLength(value);
        Finish(isLate);
    }

    public override async ValueTask DisposeAsync()
    {
        objects.MarkDisposed(inner);
        await inner.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            objects.MarkDisposed(inner);
            inner.Dispose();
        }

        base.Dispose(disposing);
    }

    private void Finish(bool isLate)
    {
        if (isLate)
        {
            faults.After();
        }
    }
}
