// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Conjecture.Internal;

/// <summary>
/// Measures how long the processor works for the current thread. Time that the thread waits for a processor doesn't count, so
/// a busy machine barely changes the result.
/// </summary>
internal static class ThreadClock
{
    private const int LinuxThreadClock = 3;
    private const int MacThreadClock = 16;

    private static readonly Func<double> Read = Choose();

    /// <summary>Whether this system can tell the time of a thread. Otherwise, the time on the clock counts.</summary>
    internal static bool IsPrecise => Read != ReadStopwatch;

    /// <summary>The time in nanoseconds, from a start that differs for each thread.</summary>
    internal static double Nanoseconds => Read();

    private static Func<double> Choose()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // Windows counts cycles at a fixed rate, which it doesn't tell.
                var rate = MeasureCycleRate();
                return () => ReadCycles() / rate;
            }

            if (Environment.Is64BitProcess && (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()))
            {
                var clock = OperatingSystem.IsMacOS() ? MacThreadClock : LinuxThreadClock;
                if (GetTime(clock, out _) == 0)
                {
                    return () => GetTime(clock, out var time) == 0 ? (time.Seconds * 1e9) + time.Nanoseconds : throw new InvalidOperationException("The thread clock stopped working.");
                }
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            // An unusual system. The time on the clock still works.
        }

        return ReadStopwatch;
    }

    private static double ReadStopwatch()
    {
        return Stopwatch.GetTimestamp() * (1e9 / Stopwatch.Frequency);
    }

    private static double ReadCycles()
    {
        return QueryThreadCycleTime(GetCurrentThread(), out var cycles) ? cycles : throw new InvalidOperationException("The thread clock stopped working.");
    }

    /// <summary>Cycles per nanosecond. The highest of several short runs is the one that no other thread interrupted.</summary>
    private static double MeasureCycleRate()
    {
        var highest = 0.0;
        for (var i = 0; i < 10; i++)
        {
            var started = ReadStopwatch();
            var cycles = ReadCycles();
            double elapsed;
            do
            {
                elapsed = ReadStopwatch() - started;
            }
            while (elapsed < 500_000);

            highest = Math.Max(highest, (ReadCycles() - cycles) / elapsed);
        }

        return highest;
    }

    [DllImport("libc", EntryPoint = "clock_gettime")]
    private static extern int GetTime(int clock, out TimeSpec time);

    [DllImport("kernel32")]
    private static extern nint GetCurrentThread();

    [DllImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryThreadCycleTime(nint thread, out ulong cycles);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct TimeSpec
    {
        internal readonly long Seconds;
        internal readonly long Nanoseconds;
    }
}