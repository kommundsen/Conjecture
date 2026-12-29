// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class DepthCheckTests(ITestOutputHelper output)
{
    private static readonly Regex Letters = new("^(a|b)*$");

    /// <summary>Methods that a large input doesn't harm. The size of the input is the number of items.</summary>
    public static TheoryData<string, Action<int>> Harmless => new()
    {
        { "nothing", static _ => { } },
        { "sort", static size => Array.Sort(Numbers(size)) },
        { "sort with LINQ", static size => Numbers(size).OrderBy(n => n % 7).ThenBy(n => -n).ToList() },
        { "sorted set", static size => new SortedSet<int>(Numbers(size)).Sum(n => (long)n) },
        { "JSON", static size => JsonSerializer.Deserialize<int[]>(JsonSerializer.Serialize(Numbers(size))) },
        { "nested JSON, which .NET limits", static size => Assert.ThrowsAny<JsonException>(() => JsonDocument.Parse(new string('[', size))) },
        { "regex", static size => Letters.IsMatch(new string('a', size)) },
        { "garbage collection", static size => { List<byte[]> all = [.. Enumerable.Range(0, size).Select(_ => new byte[200])]; GC.Collect(); GC.KeepAlive(all); } },
        { "halves", static size => Halve(size) },
        { "large variable", static _ => FillStack() },
        { "limit of 1,000", static size => CallItself(Math.Min(size, 1_000)) },
        { "limit of 10,000", static size => CallItself(Math.Min(size, 10_000)) },
        { "stops when the stack is almost full", static size => CallItselfCarefully(size) },
        { "catches that the stack is almost full", static size => CatchWhenAlmostFull(size) },
        { "goes on in another thread", static size => CallItselfElsewhere(size) },
    };

    [Theory]
    [MemberData(nameof(Harmless))]
    public void FindTooDeep_HarmlessMethod_FindsNothing(string name, Action<int> method)
    {
        output.WriteLine(name);
        Assert.Null(FindTooDeep(method));
    }

    /// <summary>On Windows, the first run in a process found nothing, but most later runs reported this method.</summary>
    [Fact]
    public void FindTooDeep_CatchesThatTheStackIsAlmostFullManyTimes_FindsNothing()
    {
        for (var i = 0; i < 10; i++)
        {
            Assert.Null(FindTooDeep(static size => CatchWhenAlmostFull(size)));
        }
    }

    /// <summary>A busy machine can hold up every run. The check then stopped at 8,192 items, so it never saw the limit.</summary>
    [Fact]
    public void FindTooDeep_RunsAreHeldUp_StillFindsTheLimit()
    {
        var runs = 0;

        Assert.Null(FindTooDeep(size =>
        {
            if (size == 8_192)
            {
                runs++;
                Thread.Sleep(200);
            }

            CallItself(Math.Min(size, 10_000));
        }));

        Assert.True(!StackDepth.IsSupported || runs == 3, $"{runs} runs with 8,192 items");
    }

    [Fact]
    public void FindTooDeep_SlowMethod_DoesNotTryLargerInput()
    {
        Assert.SkipUnless(StackDepth.IsSupported, "This system can't tell.");
        var largest = 0;

        var result = FindTooDeep(size =>
        {
            largest = Math.Max(largest, size);
            var started = ThreadClock.Nanoseconds;
            while (size == 8_192 && ThreadClock.Nanoseconds - started < 100_000_000)
            {
            }

            CallItself(size);
        });

        Assert.NotNull(result);
        Assert.Equal(8_192, largest);
    }

    [Fact]
    public void FindTooDeep_MethodThatCallsItself_SaysHowMuchAnItemTakes()
    {
        Assert.SkipUnless(StackDepth.IsSupported, "This system can't tell.");

        var result = FindTooDeep(static size => CallItself(size));

        Assert.NotNull(result);
        output.WriteLine($"{result.BytesPerItem} bytes: {string.Join(", ", result.Points)}");
        Assert.InRange(result.BytesPerItem, 16, 500);
        Assert.Equal(65_536, result.Points[^1].Size);
    }

    /// <summary>With such a call, another number of items never changes how much of a block of 64 KB is left.</summary>
    [Theory]
    [InlineData(64, 0)]
    [InlineData(64, 16)]
    [InlineData(64, 32)]
    [InlineData(64, 48)]
    [InlineData(128, 0)]
    [InlineData(128, 16)]
    [InlineData(128, 32)]
    [InlineData(128, 48)]
    public void FindTooDeep_CallTakesWholeBlocks_IsFound(int kilobytes, int kilobytesBefore)
    {
        Assert.SkipUnless(StackDepth.IsSupported, "This system can't tell.");
        const int trial = 1024;
        var other = StackOfCall(trial) - trial;
        var variables = (kilobytes * 1024) - (int)other;
        Assert.Equal(kilobytes * 1024, StackOfCall(variables));

        DepthCheck<int> check = new((size, _) => () => FillThenCallItself(kilobytesBefore * 1024, size, variables));

        Assert.NotNull(check.FindTooDeep([(new("items", static size => size), 64)], TestContext.Current.CancellationToken));
    }

    private static long StackOfCall(int variables)
    {
        return FindAddress(0, variables) - FindAddress(1, variables);
    }

    /// <summary>The address of the variables in the last call.</summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private static long FindAddress(int times, int variables)
    {
        Span<byte> bytes = stackalloc byte[variables];
        bytes[0] = 1;
        return times == 0 ? Unsafe.ByteOffset(ref Unsafe.NullRef<byte>(), ref bytes[0]) : FindAddress(times - 1, variables) + bytes[0] - 1;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static long FillThenCallItself(int before, int times, int variables)
    {
        Span<byte> bytes = stackalloc byte[before + 16];
        bytes[0] = 1;
        return FindAddress(times, variables) + bytes[0];
    }

    [Fact]
    public void Measure_LargeVariable_CountsIt()
    {
        Assert.SkipUnless(StackDepth.IsSupported, "This system can't tell.");

        // Counting starts at a whole page, so the first part of the array can be missing.
        Assert.InRange(StackDepth.Measure(static () => FillStack())!.Value, 100_000 - Environment.SystemPageSize, 200_000);
        Assert.InRange(StackDepth.Measure(static () => { })!.Value, 0, 50_000);
    }

    [Fact]
    public void Measure_MethodThrows_ReturnsNull()
    {
        Assert.Null(StackDepth.Measure(static () => throw new FormatException()));
    }

    private static DepthResult<int>? FindTooDeep(Action<int> method)
    {
        for (var i = 0; i < 50; i++)
        {
            method(12);
        }

        DepthCheck<int> check = new((size, _) => () => method(size));
        return check.FindTooDeep([(new("items", static size => size), 8_192)], TestContext.Current.CancellationToken);
    }

    private static int[] Numbers(int size)
    {
        Random random = new(1);
        return [.. Enumerable.Range(0, size).Select(_ => random.Next())];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Halve(int size)
    {
        return size == 0 ? 0 : Halve(size / 2) + Halve(size / 2) + 1;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int FillStack()
    {
        Span<byte> bytes = stackalloc byte[100_000];
        bytes.Fill(1);
        return bytes[^1];
    }

    // Optimized from the start, because .NET otherwise replaces it at some moment, and then a call takes less of the stack.
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private static int CallItself(int times)
    {
        return times == 0 ? 0 : CallItself(times - 1) + 1;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int CallItselfCarefully(int times)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        return times == 0 ? 0 : CallItselfCarefully(times - 1) + 1;
    }

    private static int CatchWhenAlmostFull(int times)
    {
        try
        {
            return CallItselfCarefully(times);
        }
        catch (InsufficientExecutionStackException)
        {
            return -1;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int CallItselfElsewhere(int times)
    {
        return times == 0 ? 0
            : RuntimeHelpers.TryEnsureSufficientExecutionStack() ? CallItselfElsewhere(times - 1) + 1
            : Task.Run(() => CallItselfElsewhere(times)).GetAwaiter().GetResult();
    }
}
