// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace Conjecture.Internal;

/// <summary>
/// Measures how much of the stack a method uses. .NET can't tell, but the system knows which parts of the memory of a new thread
/// were ever used.
/// </summary>
internal static class StackDepth
{
    private const int WithoutHugePages = 15;
    private const uint Committed = 0x1000;
    private const uint Writable = 0x04;

    private const int UnknownPart = 64 * 1024;

    /// <summary>How much is looked at in one call.</summary>
    private const int PagesInWindow = 256;

    /// <summary>The stack is used from one end to the other, so after this many unused windows, the rest is unused too.</summary>
    private const int UnusedWindows = 2;

    [ThreadStatic]
    private static Action? onGuard;

    /// <summary>Whether this system can tell. If not, <see cref="Measure"/> returns <see langword="null"/>.</summary>
    internal static bool IsSupported { get; } =
        Environment.Is64BitProcess && (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS() || OperatingSystem.IsWindows());

    /// <summary>
    /// Runs a method on a new thread, and returns how many bytes of the stack it used, to a page. Returns <see langword="null"/> when
    /// the system can't tell, or when the method throws.
    /// </summary>
    /// <param name="run">The method.</param>
    /// <param name="stackSize">The size of the stack. When it is too small, the process ends.</param>
    internal static long? Measure(Action run, int stackSize = LargeStack.Bytes64)
    {
        if (!IsSupported)
        {
            return null;
        }

        long? depth = null;
        Thread thread = new(
            () =>
            {
                try
                {
                    depth = MeasureHere(run, stackSize);
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    // It ended without a crash, and the check of the time reports exceptions.
                }
            },
            stackSize)
        {
            IsBackground = true,
            Name = "Conjecture stack",
        };
        thread.Start();
        thread.Join();
        return depth;
    }

    /// <summary>
    /// Runs a method like <see cref="Measure"/>, and also tells whether <c>RuntimeHelpers.EnsureSufficientExecutionStack</c> stopped it,
    /// even when the method caught that exception. Its handling uses the rest of the stack, so the number of bytes doesn't show it.
    /// </summary>
    internal static (long? Bytes, bool IsStopped) MeasureGuarded(Action run, int stackSize)
    {
        var isStopped = false;
        AppDomain.CurrentDomain.FirstChanceException += Watch;
        try
        {
            var bytes = Measure(
                () =>
                {
                    onGuard = () => isStopped = true;
                    run();
                },
                stackSize);
            return (bytes, isStopped);
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= Watch;
        }

        // Runs in the thread that throws, and other tests can throw at the same time.
        static void Watch(object? sender, FirstChanceExceptionEventArgs e)
        {
            if (e.Exception is InsufficientExecutionStackException)
            {
                onGuard?.Invoke();
            }
        }
    }

    /// <summary>Starts to watch the stack of this thread, or returns <see langword="null"/> when the system can't tell how much is used.</summary>
    /// <param name="stackSize">The size of the stack.</param>
    internal static StackGauge? WatchHere(int stackSize)
    {
        if (!IsSupported)
        {
            return null;
        }

        var (top, length, page) = PrepareHere(stackSize);
        return new(known => OperatingSystem.IsWindows() ? FindUsed(top, length, page) : known + FindUsed(top - (nint)known, length - (nint)known, page));
    }

    private static long? MeasureHere(Action run, int stackSize)
    {
        var (top, length, page) = PrepareHere(stackSize);
        var before = FindUsed(top, length, page);
        run();
        var after = FindUsed(top, length, page);
        return after > before ? after : after is null || before is null ? null : 0;
    }

    private static (nint Top, nint Length, int Page) PrepareHere(int stackSize)
    {
        var page = Environment.SystemPageSize;
        var top = Address() / page * page;

        // The part at the end isn't looked at, because it can be protected, and the part at the start is already in use.
        var length = (nint)(stackSize - UnknownPart);
        if (OperatingSystem.IsLinux())
        {
            // A huge page counts as used as a whole. When this fails, there are none.
            _ = SetAdvice(top - length, length, WithoutHugePages);
        }

        return (top, length, page);
    }

    /// <summary>An address in the stack of this thread, below everything that is in use.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static nint Address()
    {
        byte local = 0;
        return Unsafe.ByteOffset(ref Unsafe.NullRef<byte>(), ref local);
    }

    /// <summary>The number of bytes from <paramref name="top"/> down to the last page that was ever used.</summary>
    private static long? FindUsed(nint top, nint length, int page)
    {
        try
        {
            return OperatingSystem.IsWindows() ? FindCommitted(top) : FindInMemory(top, length, page);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    private static long? FindCommitted(nint top)
    {
        var size = Marshal.SizeOf<Region>();
        if (QueryMemory(top, out var region, size) == 0)
        {
            return null;
        }

        // From the end of the stack up: pages without memory, a few with a guard, and then all the used ones.
        nint? used = null;
        for (var address = region.AllocationStart; address < top; address = region.Start + region.Length)
        {
            if (QueryMemory(address, out region, size) == 0)
            {
                return null;
            }

            used = region is { State: Committed, Protection: Writable } ? used ?? region.Start : null;
        }

        return used is { } start ? Math.Max(0, top - start) : 0;
    }

    private static long? FindInMemory(nint top, nint length, int page)
    {
        var states = new byte[PagesInWindow];
        var window = (nint)PagesInWindow * page;
        long used = 0;
        var unused = 0;
        for (var end = top; end > top - length && unused < UnusedWindows; end -= window)
        {
            window = Math.Min(window, end - (top - length));
            var start = end - window;
            Array.Clear(states);
            if (GetPagesInMemory(start, window, states) != 0)
            {
                return null;
            }

            var first = Array.FindIndex(states, static state => (state & 1) != 0);
            if (first < 0)
            {
                unused++;
                continue;
            }

            unused = 0;
            used = top - (start + ((nint)first * page));
        }

        return used;
    }

    [DllImport("libc", EntryPoint = "mincore")]
    private static extern int GetPagesInMemory(nint start, nint length, [Out] byte[] states);

    [DllImport("libc", EntryPoint = "madvise")]
    private static extern int SetAdvice(nint start, nint length, int advice);

    [DllImport("kernel32", EntryPoint = "VirtualQuery")]
    private static extern nint QueryMemory(nint address, out Region region, nint length);

    /// <summary>MEMORY_BASIC_INFORMATION for 64 bits.</summary>
    [StructLayout(LayoutKind.Sequential)]
    [SuppressMessage("Style", "IDE0044:Add readonly modifier", Justification = "Windows fills it.")]
    private readonly struct Region
    {
        internal readonly nint Start;
        internal readonly nint AllocationStart;
        internal readonly uint AllocationProtection;
        internal readonly uint Partition;
        internal readonly nint Length;
        internal readonly uint State;
        internal readonly uint Protection;
        internal readonly uint Kind;
    }
}
