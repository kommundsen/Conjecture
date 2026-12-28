// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

/// <summary>How the stack that a method needs grows for one kind of input.</summary>
/// <param name="Shape">The kind of input.</param>
/// <param name="BytesPerItem">How much of the stack one more item takes.</param>
/// <param name="Points">Sizes, and the bytes of the stack that each used.</param>
internal sealed record DepthResult<TInput>(InputShape<TInput> Shape, double BytesPerItem, IReadOnlyList<(int Size, long Bytes)> Points);

/// <summary>
/// Looks for a kind of input that makes a method call itself once more for each item, or for every few. A long input like that
/// fills the stack, and then .NET ends the process.
/// </summary>
/// <param name="prepare">Makes what one run needs, and returns the run. Gets the number of items and the input.</param>
internal sealed class DepthCheck<TInput>(Func<int, TInput, Action> prepare)
{
    /// <summary>
    /// A call takes at least about 24 bytes, and mostly around 100. Sorting and balanced trees need less than 2 for each item, because
    /// their depth grows with the logarithm.
    /// </summary>
    private const double FewestBytesPerItem = 8;

    /// <summary>Less than this can be a single method with large variables.</summary>
    private const long FewestBytes = 32 * 1024;

    /// <summary>
    /// Far more than most threads have, so no larger input is needed to be sure. The inputs also stay small enough for the stack that
    /// the check has itself.
    /// </summary>
    private const long CertainBytes = 16 * 1024 * 1024;

    private const int Factor = 4;
    private const int MostItems = 65_536;

    /// <summary>Some code refuses input that is nested a few thousand levels deep, so a smaller input can't tell.</summary>
    private const int FewestItems = 4_096;

    /// <summary>The input doesn't get larger when the processor works longer than this for a run, in nanoseconds.</summary>
    private const double LongestWork = 62_500_000;

    /// <summary>The same for the time on the clock, for methods that wait. A busy machine can hold up a fast one for a tenth of a second.</summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(1);

    /// <summary>What <c>RuntimeHelpers.EnsureSufficientExecutionStack</c> wants to be left of the stack.</summary>
    private const int Sufficient = 128 * 1024;

    /// <summary>Windows rounds the size of a stack up to this.</summary>
    private const int Block = Sufficient / 2;

    /// <summary>How much a method can need more or less than the last time, without being another method.</summary>
    private const int Tolerance = Block / 4;

    /// <summary>How many sizes to try, to find one that almost fills a small stack.</summary>
    private const int AttemptsToFit = 10;

    private static readonly TimeSpan LongestSearch = TimeSpan.FromSeconds(4);

    /// <summary>Returns the first kind of input that needs more of the stack for each item, or <see langword="null"/> if none does.</summary>
    /// <param name="candidates">Kinds of input, and a size for each that doesn't take long.</param>
    /// <param name="cancellationToken">Stops the search between two runs.</param>
    internal DepthResult<TInput>? FindTooDeep(IEnumerable<(InputShape<TInput> Shape, int Size)> candidates, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        foreach (var (shape, size) in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Stopwatch.GetElapsedTime(started) > LongestSearch)
            {
                return null;
            }

            if (IsDeep(size, Measure(shape, size)) && Confirm(shape, size, cancellationToken) is { } result)
            {
                return result;
            }
        }

        return null;
    }

    private static bool IsDeep(int size, long? bytes)
    {
        return bytes >= Math.Max(FewestBytes, size * FewestBytesPerItem);
    }

    /// <summary>Goes on with larger inputs, because code that limits its depth stops needing more at some size.</summary>
    private DepthResult<TInput>? Confirm(InputShape<TInput> shape, int size, CancellationToken cancellationToken)
    {
        List<(int Size, long Bytes)> points = [];
        for (size /= Factor; ; size = Math.Min(MostItems, size * Factor))
        {
            cancellationToken.ThrowIfCancellationRequested();

            // The first run can still use code that .NET hasn't optimized, which needs more.
            var first = MeasureTimed(shape, size);
            var second = first.Bytes is null ? default : MeasureTimed(shape, size);
            var bytes = second.Bytes is { } again ? Math.Min(first.Bytes!.Value, again) : -1;
            if (bytes < 0)
            {
                return null;
            }

            points.Add((size, bytes));
            if (points.Count > 1 && bytes >= CertainBytes)
            {
                break;
            }

            if (size >= MostItems || (points.Count > 1 && first.IsLong && second.IsLong))
            {
                break;
            }
        }

        if (points.Count < 2 || (size < FewestItems && points[^1].Bytes < CertainBytes))
        {
            return null;
        }

        var (small, large) = (points[^2], points[^1]);
        var bytesPerItem = (large.Bytes - small.Bytes) / (double)(large.Size - small.Size);
        return bytesPerItem >= FewestBytesPerItem && IsDeep(large.Size, large.Bytes) && !IsGuarded(shape, large.Size, large.Bytes, bytesPerItem)
            ? new(shape, bytesPerItem, points)
            : null;
    }

    /// <summary>
    /// Whether the method stops, or goes on in another thread, when little of the stack is left. Runs it with a stack that is just large
    /// enough, but so small that <c>EnsureSufficientExecutionStack</c> throws near the end.
    /// </summary>
    private bool IsGuarded(InputShape<TInput> shape, int size, long bytes, double bytesPerItem)
    {
        for (var attempt = 0; attempt < AttemptsToFit; attempt++)
        {
            // A little less than a whole number of blocks, so that the smallest stack that is safe is small enough on every system.
            size = Math.Max(1, size - Math.Max(1, (int)(((bytes % Block) + Tolerance) / bytesPerItem)));

            // The same input each time, because another random one could need more.
            var input = shape.Create(size);
            if (Measure(input, size) is not { } needed)
            {
                return true;
            }

            var stackSize = (int)((needed + (2 * Block) - 1) / Block) * Block;
            if (stackSize - needed < Sufficient - (2 * Tolerance))
            {
                return IsStopped(input, size, needed, stackSize);
            }

            // Calls with large variables don't fit into the blocks each time.
            bytes = needed;
        }

        return true;
    }

    private bool IsStopped(TInput input, int size, long needed, int stackSize)
    {
        try
        {
            var (used, isStopped) = StackDepth.MeasureGuarded(prepare(size, input), stackSize);
            return isStopped || !(used > needed - Tolerance);
        }
        catch (RunFailedException)
        {
            return true;
        }
    }

    /// <summary>Also tells whether the method itself took long. A thread with a large stack can take longer to start and end.</summary>
    private (long? Bytes, bool IsLong) MeasureTimed(InputShape<TInput> shape, int size)
    {
        var isLong = false;
        var bytes = Measure(
            shape.Create(size),
            size,
            run => () =>
            {
                var (started, worked) = (Stopwatch.GetTimestamp(), ThreadClock.Nanoseconds);
                run();
                isLong = ThreadClock.Nanoseconds - worked > LongestWork || Stopwatch.GetElapsedTime(started) > LongestWait;
            });
        return (bytes, isLong);
    }

    private long? Measure(InputShape<TInput> shape, int size)
    {
        return Measure(shape.Create(size), size);
    }

    private long? Measure(TInput input, int size, Func<Action, Action>? wrap = null)
    {
        try
        {
            var run = prepare(size, input);
            return StackDepth.Measure(wrap is null ? run : wrap(run));
        }
        catch (RunFailedException)
        {
            // The input can't be this large.
            return null;
        }
    }
}
