// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Adds up the memory that an example allocates, on all threads that work for it. .NET only counts for one thread or for the whole
/// process, where other tests run too. So this counts while a thread is in the execution context of the example.
/// </summary>
internal sealed class AllocationMeter
{
    private static readonly AsyncLocal<AllocationMeter?> Current = new(static change =>
    {
        var allocated = GC.GetAllocatedBytesForCurrentThread();
        change.PreviousValue?.Add(allocated - allocatedBefore);
        allocatedBefore = allocated;
    });

    [ThreadStatic]
    private static long allocatedBefore;

    // Of the example that this one is inside of.
    private readonly AllocationMeter? outer;
    private long bytes;

    /// <summary>Starts to count for the calling method and what it starts.</summary>
    internal AllocationMeter()
    {
        outer = Current.Value;
        Current.Value = this;
    }

    /// <summary>What was allocated until <see cref="Stop"/>, also if it isn't in use anymore.</summary>
    internal long Bytes => Interlocked.Read(ref bytes);

    internal void Stop()
    {
        Current.Value = outer;
    }

    private void Add(long count)
    {
        for (var meter = this; meter is not null; meter = meter.outer)
        {
            Interlocked.Add(ref meter.bytes, count);
        }
    }
}