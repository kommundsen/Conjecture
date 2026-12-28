// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>A kind of input that can have any size, such as sorted items.</summary>
/// <param name="Description">What the message of a failure says. <see langword="null"/> when the test makes the input itself.</param>
/// <param name="Create">Makes the input for a number of items.</param>
internal sealed record InputShape<TInput>(string? Description, Func<int, TInput> Create);

/// <summary>How the time grows for one kind of input.</summary>
/// <param name="Shape">The kind of input.</param>
/// <param name="Power">1 when twice the items take twice as long, 2 when they take four times as long.</param>
/// <param name="IsExplosive">Whether a few more items already multiply the time.</param>
/// <param name="Points">Sizes, and the time in nanoseconds of each.</param>
internal sealed record GrowthResult<TInput>(InputShape<TInput> Shape, double Power, bool IsExplosive, IReadOnlyList<(int Size, double Nanoseconds)> Points)
{
    /// <summary>A few items of the largest input, in their order, when the description doesn't name them.</summary>
    internal string? Sample { get; init; }

    internal static double PowerBetween((int Size, double Nanoseconds) small, (int Size, double Nanoseconds) large)
    {
        return Math.Log(large.Nanoseconds / small.Nanoseconds) / Math.Log((double)large.Size / small.Size);
    }
}

/// <summary>Measures how the time of a method grows with its input.</summary>
/// <param name="prepare">Makes what one run needs, which doesn't count, and returns the run. Gets the number of items and the input.</param>
/// <param name="limit">The highest power that is fine.</param>
internal sealed class GrowthMeter<TInput>(Func<int, TInput, Action> prepare, double limit)
{
    internal const int SmallestSize = 12;
    private const int MostItems = 65_536;

    /// <summary>The large input is compared with this many small ones that have as many items together.</summary>
    private const int MostParts = 64;
    private const int FewestItemsInPart = 16;

    private const int FewestRounds = 3;
    private const int MostRounds = 12;

    /// <summary>How many of the last rounds count for the small inputs. Earlier ones can be slower, because .NET optimizes code while it runs.</summary>
    private const int RecentRounds = 5;

    /// <summary>
    /// How close to the limit a power must be to try larger inputs. Work that is done once for each item hides a slow part in
    /// small ones.
    /// </summary>
    private const double Suspicious = 0.3;

    /// <summary>Nobody writes a polynomial like this on purpose, so the time is exponential.</summary>
    private const double ExplosivePower = 5;

    /// <summary>Exponential time must grow this much, 32 times, before the size has doubled.</summary>
    private static readonly double ExplosiveGrowth = Math.Pow(2, ExplosivePower);

    /// <summary>Enough when the runs get too long to go on. Random items differ by less.</summary>
    private const double ExplosiveGrowthOfLongRuns = 8;

    /// <summary>Nanoseconds for one item. Reading it from slow memory takes less, unless it has many parts.</summary>
    private const double SlowestMemory = 2_000;

    private const int ConfirmingFactor = 4;
    private const int ConfirmingSteps = 2;
    private const int ConfirmingRuns = 3;
    private const int RunsBeforeConfirming = 5;
    private const int RunsOfPieces = 3;

    /// <summary>
    /// When the cost of each item simply adds up, an input takes as long as its pieces. The limit for the power would be too strict,
    /// because equal items that are next to each other, as after sorting, stay together in the pieces.
    /// </summary>
    private const double MoreThanPieces = 1.5;

    /// <summary>Nanoseconds. The next step takes about 16 times as long when the time is quadratic, and a run can't be stopped.</summary>
    private const double LongestBeforeNextStep = 250_000_000;

    private const double LongEnough = 20_000_000;
    private const double LongEnoughToStop = 125_000_000;
    private const int ScreenedItems = 8_192;
    private const int ScreenedFactor = 4;
    private const int ScreeningRuns = 3;

    /// <summary>Nanoseconds that are added to each time in a quick look, so that very short ones don't seem to grow.</summary>
    private const double Unclear = 2_000;

    private const double LongEnoughToScreen = 1_000_000;
    private const double LongestComparison = 1_500_000_000;
    private const double Noticeable = 10_000;

    private readonly List<(InputShape<TInput> Shape, int Size)> tried = [];

    /// <summary>Cuts an input into pieces, with the size of each. <see langword="null"/> when only the user can make an input.</summary>
    internal Func<TInput, int, IEnumerable<(int Size, TInput Piece)>>? Split { get; init; }

    private StackGauge? stack;
    private InputShape<TInput>? deepest;

    /// <summary>Every kind of input so far, with a size that doesn't take long. The one that seems to need the most of the stack comes first.</summary>
    internal IEnumerable<(InputShape<TInput> Shape, int Size)> Tried => tried.OrderBy(input => input.Shape == deepest ? 0 : 1);

    private int MostItemsForStack => stack?.MostItems ?? int.MaxValue;

    /// <summary>Keeps the inputs small enough for the stack of this thread, which runs the method from now on.</summary>
    internal void WatchStack(StackGauge? gauge)
    {
        stack = gauge;
    }

    /// <summary>Looks for a kind of input that fills the stack, among the ones that were tried.</summary>
    internal DepthResult<TInput>? FindTooDeep(CancellationToken cancellationToken)
    {
        return new DepthCheck<TInput>(prepare).FindTooDeep(Tried.DistinctBy(input => input.Shape.Description), cancellationToken);
    }

    internal GrowthResult<TInput>? MeasureTooFast(InputShape<TInput> shape, CancellationToken cancellationToken)
    {
        var result = Measure(shape, cancellationToken);
        return !result.IsExplosive && result.Power <= limit ? null
            : !IsSlowerThanItsPieces(result, cancellationToken) ? null
            : result.IsExplosive ? result
            : Confirm(result, cancellationToken);
    }

    /// <summary>
    /// Whether an input takes longer than its own pieces together. Another small input can lack a few items that cost much more than
    /// all the others, and then even a linear method seems too slow for the large one. The pieces have the same items.
    /// </summary>
    private bool IsSlowerThanItsPieces(GrowthResult<TInput> result, CancellationToken cancellationToken)
    {
        if (Split is null)
        {
            return true;
        }

        var size = result.Points[^1].Size;
        var input = result.Shape.Create(size);
        (int, TInput)[] pieces = [.. Split(input, PartsOf(size))];
        var whole = double.MaxValue;
        List<double> together = [];
        for (var total = 0.0; together.Count < RunsOfPieces && total < LongestComparison; total += whole + together[^1])
        {
            cancellationToken.ThrowIfCancellationRequested();
            whole = Math.Min(whole, TimesOf([(size, input)]).Run);
            together.Add(TimesOf(pieces).Run);
        }

        return whole > together.Order().ElementAt(together.Count / 2) * MoreThanPieces;
    }

    private static int PartsOf(int size)
    {
        return Math.Clamp(size / FewestItemsInPart, 2, MostParts);
    }

    /// <summary>
    /// A large input that is spread out in memory takes longer for each item, because it doesn't fit in the cache of the processor,
    /// and because collecting garbage takes longer. That stops at some size, while a slow method goes on. Returns
    /// <see langword="null"/> when a larger input shows that it stopped.
    /// </summary>
    private GrowthResult<TInput>? Confirm(GrowthResult<TInput> result, CancellationToken cancellationToken)
    {
        var (size, time) = result.Points[^1];
        if (time / size > SlowestMemory)
        {
            return result;
        }

        // Measured again, because .NET may not have optimized the code yet the last time.
        cancellationToken.ThrowIfCancellationRequested();
        time = Math.Min(time, LowestTime(result.Shape.Create(size), size, RunsBeforeConfirming));
        List<(int Size, double Nanoseconds)> points = [.. result.Points.SkipLast(1), (size, time)];
        for (var step = 0; step < ConfirmingSteps; step++)
        {
            if (GoesOnGrowing(result.Shape, points, cancellationToken) is not { } preparation)
            {
                return null;
            }

            // A step can be the one where the input outgrows the cache, so another one follows, unless it would take too long or
            // could fill the stack. The stack has room for an input four times as large as the ones that are safe.
            (size, time) = points[^1];
            if (time / size > SlowestMemory || time > LongestBeforeNextStep || preparation > LongestBeforeNextStep || size > MostItemsForStack)
            {
                break;
            }
        }

        return result with { Points = points };
    }

    /// <summary>
    /// Measures an input a few times as large as the last one, and adds it to <paramref name="points"/>. Returns the time it took to
    /// make that input, or <see langword="null"/> when the time doesn't grow too fast any more.
    /// </summary>
    private double? GoesOnGrowing(InputShape<TInput> shape, List<(int Size, double Nanoseconds)> points, CancellationToken cancellationToken)
    {
        var (size, time) = points[^1];
        var larger = size * ConfirmingFactor;
        var started = ThreadClock.Nanoseconds;
        var input = shape.Create(larger);
        var creation = ThreadClock.Nanoseconds - started;
        var largerTime = double.MaxValue;
        var longestPreparation = 0.0;
        var total = 0.0;
        for (var i = 0; i < ConfirmingRuns && total < LongestComparison; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (run, preparation) = LowestTimes([(larger, input)], 1);
            total += run;
            longestPreparation = Math.Max(longestPreparation, preparation);
            largerTime = Math.Min(largerTime, run);
            if (Math.Log(largerTime / time) / Math.Log(ConfirmingFactor) < limit + Suspicious)
            {
                return null;
            }
        }

        points.Add((larger, largerTime));
        return creation + longestPreparation;
    }

    /// <summary>The runtime compiles a method again after 30 calls, in the background, which would make later runs faster.</summary>
    internal void WarmUp(int size, TInput input)
    {
        for (var round = 0; round < 3; round++)
        {
            for (var i = 0; i < 40; i++)
            {
                prepare(size, input)();
            }

            // The runtime waits until no new code has started for 100 ms.
            Thread.Sleep(110);
        }

        stack?.Start();
    }

    /// <summary>
    /// A quick look at one kind of input, to choose which ones to measure. Returns about how fast the time grows: the time itself says
    /// little, because some items cost much work and still take equally long each.
    /// </summary>
    internal double Screen(InputShape<TInput> shape, CancellationToken cancellationToken)
    {
        List<(int Size, double Nanoseconds)> points = [];
        if (GoUp(shape, points, ScreenedItems, LongEnoughToScreen, runs: 1, cancellationToken) is not null)
        {
            return double.PositiveInfinity;
        }

        var size = points[^1].Size;
        tried.Add((shape, size));
        var small = size / ScreenedFactor;
        var smallTime = LowestTime(shape.Create(small), small, ScreeningRuns);
        var time = LowestTime(shape.Create(size), size, ScreeningRuns);
        return Math.Log((time + Unclear) / (smallTime + Unclear)) / Math.Log(size / (double)small);
    }

    private GrowthResult<TInput> Measure(InputShape<TInput> shape, CancellationToken cancellationToken)
    {
        List<(int Size, double Nanoseconds)> points = [];
        if (GoUp(shape, points, MostItems, LongEnough, runs: 3, cancellationToken) is { } explosive)
        {
            return explosive;
        }

        var size = points[^1].Size;
        tried.Add((shape, size));
        var result = PowerAt(shape, size, cancellationToken);
        while (result.Power > limit - Suspicious && result.Power <= limit && size < Math.Min(MostItems, MostItemsForStack)
            && result.Time < LongEnoughToStop && result.Preparation < LongEnough)
        {
            size = Math.Min(Math.Min(MostItems, MostItemsForStack), size * 2);
            result = PowerAt(shape, size, cancellationToken);
            NoteStack(shape, size);
            points.Add((size, result.Time));
        }

        return new(shape, result.Power, false, points);
    }

    /// <summary>
    /// Adds times for larger and larger inputs to <paramref name="points"/>, until one takes long enough. Returns a result only when
    /// the time is exponential.
    /// </summary>
    private GrowthResult<TInput>? GoUp(
        InputShape<TInput> shape,
        List<(int Size, double Nanoseconds)> points,
        int mostItems,
        double longEnough,
        int runs,
        CancellationToken cancellationToken)
    {
        var size = SmallestSize;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (time, preparation) = LowestTimes([(size, shape.Create(size))], runs);
            points.Add((size, time));
            NoteStack(shape, size);
            var isLast = time > longEnough || preparation > longEnough;
            if (isLast)
            {
                // Measured again, because one slow moment must not end the search, and must not hide a jump in time.
                for (var i = Math.Max(0, points.Count - 3); i < points.Count; i++)
                {
                    var known = points[i];
                    (time, preparation) = LowestTimes([(known.Size, shape.Create(known.Size))], 1);
                    time = Math.Min(time, known.Nanoseconds);
                    points[i] = (known.Size, time);
                }
            }

            if (points.Count > 2 && time > Noticeable && IsExplosive(points, isLast))
            {
                // Measured again, because one slow moment must not fail a test.
                var again = points.TakeLast(3).Select(p => (p.Size, LowestTime(shape.Create(p.Size), p.Size, 5))).ToList();
                if (IsExplosive(again, isLast) && GoesOnExploding(shape, again, cancellationToken))
                {
                    return new(shape, double.PositiveInfinity, true, again);
                }
            }

            // An input that takes long to make stops at a smaller size, because each run needs a new one.
            var most = Math.Min(mostItems, MostItemsForStack);
            if (time > longEnough || preparation > longEnough || size >= most)
            {
                return null;
            }

            size = Math.Min(most, size + NextStep(points));
        }
    }

    private void NoteStack(InputShape<TInput> shape, int size)
    {
        if (stack?.Note(size) == true)
        {
            deepest = shape;
        }
    }

    /// <summary>
    /// Goes on with larger inputs, because each size of random items has other ones, and a few that cost much work look like a jump
    /// in time. Such jumps add up to a few times as much, and exponential time soon multiplies it. Adds to <paramref name="points"/>.
    /// </summary>
    private bool GoesOnExploding(InputShape<TInput> shape, List<(int Size, double Nanoseconds)> points, CancellationToken cancellationToken)
    {
        var first = points[0];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var last = points[^1];
            var growth = last.Nanoseconds / first.Nanoseconds;
            if (growth >= ExplosiveGrowth)
            {
                return true;
            }

            // A larger input could take minutes.
            if (last.Nanoseconds > LongEnoughToStop)
            {
                return growth >= ExplosiveGrowthOfLongRuns && GrowthResult<TInput>.PowerBetween(first, last) > ExplosivePower;
            }

            if (last.Size >= first.Size * 2 || growth <= 1)
            {
                return false;
            }

            // The growth so far says more than the last step, which can have been a small one by chance.
            var rate = Math.Log(growth) / (last.Size - first.Size);
            var size = Math.Min(first.Size * 2, last.Size + Math.Max(1, (int)Math.Min(first.Size, Math.Log(8) / rate)));
            points.Add((size, LowestTime(shape.Create(size), size, 3)));
        }
    }

    /// <summary>Goes up in steps that make a run take at most about eight times as long, because a run can't be stopped.</summary>
    private static int NextStep(List<(int Size, double Nanoseconds)> points)
    {
        var last = points[^1];
        if (last.Size < 40 || points.Count < 2)
        {
            return 2;
        }

        var rate = Math.Log(last.Nanoseconds / points[^2].Nanoseconds) / (last.Size - points[^2].Size);
        return rate <= 0 ? last.Size : (int)Math.Clamp(Math.Log(8) / rate, 1, last.Size);
    }

    /// <summary>
    /// Whether the last three points grow too fast for a polynomial. Each step must, unless there may be no larger input to look at:
    /// the speed of a busy machine changes, so one step can look flat.
    /// </summary>
    private static bool IsExplosive(IReadOnlyList<(int Size, double Nanoseconds)> points, bool isLast)
    {
        var (small, middle, large) = (points[^3], points[^2], points[^1]);
        return isLast
            ? GrowthResult<TInput>.PowerBetween(small, large) > ExplosivePower
            : GrowthResult<TInput>.PowerBetween(small, middle) > ExplosivePower && GrowthResult<TInput>.PowerBetween(middle, large) > ExplosivePower;
    }

    /// <summary>
    /// Compares a large input with small ones that have as many items together. Both take about equally long when the time is
    /// linear, so a busy machine slows both down. The lowest time of the large one counts, and the middle one of the small ones:
    /// that can hide a slow method now and then, but it doesn't fail a good one.
    /// </summary>
    private (double Power, double Time, double Preparation) PowerAt(InputShape<TInput> shape, int size, CancellationToken cancellationToken)
    {
        var parts = PartsOf(size);
        (int, TInput)[] large = [(size, shape.Create(size))];
        (int, TInput)[] small = [.. Enumerable.Range(0, parts).Select(_ => (size / parts, shape.Create(size / parts)))];
        List<double> smallTimes = [];
        var total = 0.0;
        var largeTime = double.MaxValue;
        var largePreparation = double.MaxValue;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (time, preparation) = TimesOf(large);
            smallTimes.Add(TimesOf(small).Run);
            total += time + smallTimes[^1];
            largeTime = Math.Min(largeTime, time);
            largePreparation = Math.Min(largePreparation, preparation);
            double[] recent = [.. smallTimes.TakeLast(RecentRounds).Order()];
            var middle = recent[recent.Length / 2];
            var power = 1 + (Math.Log(largeTime / middle) / Math.Log(parts));

            // A slow method can still look fast while the small inputs get faster.
            var isSettled = smallTimes[^1] > middle * 0.9;
            var isEnough = (power <= limit && isSettled) || (total > LongestComparison && smallTimes.Count >= RecentRounds);
            if (smallTimes.Count == MostRounds || (smallTimes.Count >= FewestRounds && isEnough))
            {
                return (power, largeTime, largePreparation);
            }
        }
    }

    internal double LowestTime(TInput input, int size, int runs)
    {
        return LowestTimes([(size, input)], runs).Run;
    }

    private (double Run, double Preparation) LowestTimes((int Size, TInput Input)[] inputs, int runs)
    {
        List<(double Run, double Preparation)> times = [.. Enumerable.Range(0, runs).Select(_ => TimesOf(inputs))];
        return (times.Min(t => t.Run), times.Min(t => t.Preparation));
    }

    private (double Run, double Preparation) TimesOf((int Size, TInput Input)[] inputs)
    {
        var started = ThreadClock.Nanoseconds;
        Action[] runs = [.. inputs.Select(input => prepare(input.Size, input.Input))];
        var prepared = ThreadClock.Nanoseconds;
        foreach (var run in runs)
        {
            run();
        }

        return (Math.Max(1, ThreadClock.Nanoseconds - prepared), prepared - started);
    }
}