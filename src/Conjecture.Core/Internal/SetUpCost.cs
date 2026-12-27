// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Globalization;

using Microsoft.Extensions.Logging;

namespace Conjecture.Internal;

/// <summary>
/// Adds up how long the setup and cleanup of a property's examples take, to suggest running a slow setup once.
/// </summary>
internal sealed class SetUpCost
{
    /// <summary>What running the setup again must cost before it's worth a message.</summary>
    private static readonly TimeSpan NoticeableTotal = TimeSpan.FromSeconds(1);

    /// <summary>Below this, the time is mostly that of the test framework and Conjecture, which a shared setup doesn't save.</summary>
    private static readonly TimeSpan NoticeablePerExample = TimeSpan.FromMilliseconds(1);

    private readonly long started = Stopwatch.GetTimestamp();
    private readonly Lock gate = new();
    private TimeSpan setUp;
    private int examples;

    /// <summary>Adds the setup and cleanup of one example. An example that took too long can still end while another one runs.</summary>
    internal void Add(TimeSpan time)
    {
        lock (gate)
        {
            setUp += time;
            examples++;
        }
    }

    /// <summary>Writes the hint if most of the property's time went to running the setup again.</summary>
    /// <param name="logger">Where to write it.</param>
    /// <param name="runOnce">What the test framework has for a setup that runs once, such as "a class fixture".</param>
    internal void Report(ILogger logger, string runOnce)
    {
        lock (gate)
        {
            if (Describe(setUp, examples, Stopwatch.GetElapsedTime(started), runOnce) is { } hint)
            {
                Log.SlowSetUp(logger, hint);
            }
        }
    }

    internal static string? Describe(TimeSpan setUp, int examples, TimeSpan total, string runOnce)
    {
        if (examples < 2)
        {
            return null;
        }

        var perExample = setUp / examples;
        var lost = setUp - perExample;
        return lost < NoticeableTotal || perExample < NoticeablePerExample || lost < total / 2
            ? null
            : string.Create(
                CultureInfo.InvariantCulture,
                $"Setup and cleanup took {setUp.TotalSeconds:0.0} of {total.TotalSeconds:0.0} seconds, because they ran for each of {examples:N0} examples. If the examples can share the slow part, move it to {runOnce}, which runs once.");
    }
}
