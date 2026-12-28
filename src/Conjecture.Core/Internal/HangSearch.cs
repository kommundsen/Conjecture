// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

/// <summary>
/// Looks for the few items that make a method never end. Each such call keeps a processor busy until the process ends, so this makes
/// at most one for each side: it tries longer and longer parts of the input, and stops at the first one that doesn't end.
/// </summary>
/// <param name="prepare">Makes what one run needs, and returns the run. Gets the number of items and the input.</param>
/// <param name="limit">How long a part may take.</param>
internal sealed class HangSearch<T>(Func<int, T[], Action> prepare, TimeSpan limit)
{
    /// <summary>Up to this many items, every length is tried. After that, the steps get larger.</summary>
    private const int LengthsInFull = 256;

    private static readonly TimeSpan LongestSide = TimeSpan.FromSeconds(5);

    /// <summary>Returns a part of <paramref name="input"/> that takes too long as well, or <see langword="null"/> when there is no smaller one.</summary>
    /// <param name="input">The input of the call that didn't end.</param>
    /// <param name="harmless">An input of a call that ended, or an empty one if none did.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    internal async Task<T[]?> FindPart(T[] input, T[] harmless, CancellationToken cancellationToken)
    {
        // The call that didn't end can hold a lock. Then no call ends any more, whatever its input is.
        if (await FindHanging([harmless], cancellationToken) is not null)
        {
            return null;
        }

        var start = await FindHanging(Lengths(input).Select(length => input[..length]), cancellationToken) ?? input;
        var part = await FindHanging(Lengths(start).Select(length => start[^length..]), cancellationToken) ?? start;
        return part.Length < input.Length ? part : null;
    }

    private static IEnumerable<int> Lengths(T[] input)
    {
        for (var length = 1; length < input.Length; length += Math.Max(1, length / LengthsInFull))
        {
            yield return length;
        }
    }

    private async Task<T[]?> FindHanging(IEnumerable<T[]> inputs, CancellationToken cancellationToken)
    {
        RunWatch<T[]> watch = new(prepare);
        var started = Stopwatch.GetTimestamp();
        var work = LargeStack.Run(() =>
        {
            foreach (var input in inputs.TakeWhile(_ => Stopwatch.GetElapsedTime(started) < LongestSide))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    watch.Prepare(input.Length, input)();
                }
                catch (RunFailedException)
                {
                    // It ended.
                }
            }
        });
        return (await watch.WaitFor(work, limit, cancellationToken))?.Input;
    }
}
