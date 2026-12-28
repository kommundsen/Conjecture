// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Knows which calls can follow each other, so that every chain gets the length that was drawn and ends with the right type.</summary>
internal sealed class CallGraph
{
    private readonly ChainCall[] calls;
    private readonly int[] lengths;

    // For each number of calls that are left and each type, whether a chain can end that way. The start is the last type.
    private readonly bool[][] canEnd;

    // For each call, the type that it returns, and for each type, which calls fit.
    private readonly int[] outputs;
    private readonly bool[][] fits;

    internal CallGraph(Type start, Type result, IReadOnlyList<ChainCall> calls, int minCalls, int maxCalls)
    {
        this.calls = [.. calls];
        Type[] types = [.. calls.Select(static call => call.Output).Distinct(), start];
        Start = types.Length - 1;
        outputs = [.. calls.Select(call => Array.IndexOf(types, call.Output))];
        fits = [.. types.Select(type => calls.Select(call => call.Input.IsAssignableFrom(type)).ToArray())];
        canEnd = new bool[maxCalls + 1][];
        canEnd[0] = [.. types.Select(result.IsAssignableFrom)];
        for (var left = 1; left <= maxCalls; left++)
        {
            canEnd[left] = [.. types.Select((_, type) => CallsFor(type, left).Any())];
        }

        lengths = [.. Enumerable.Range(minCalls, maxCalls - minCalls + 1).Where(length => canEnd[length][Start])];
    }

    internal int Start { get; }

    /// <summary>The numbers of calls that a chain can have.</summary>
    internal IReadOnlyList<int> Lengths => lengths;

    internal int OutputOf(int call)
    {
        return outputs[call];
    }

    /// <summary>The calls that fit <paramref name="type"/>, when a chain needs <paramref name="left"/> more calls with this one.</summary>
    internal IEnumerable<int> CallsFor(int type, int left)
    {
        return Enumerable.Range(0, calls.Length).Where(call => fits[type][call] && canEnd[left - 1][outputs[call]]);
    }

    /// <summary>The calls that no chain has.</summary>
    internal IEnumerable<ChainCall> FindUnused()
    {
        var used = new bool[calls.Length];
        HashSet<int> types = [Start];
        for (var before = 0; before < canEnd.Length - 1 && types.Count > 0; before++)
        {
            HashSet<int> next = [];
            foreach (var type in types)
            {
                foreach (var call in lengths.Where(length => length > before).SelectMany(length => CallsFor(type, length - before)).Distinct())
                {
                    used[call] = true;
                    next.Add(outputs[call]);
                }
            }

            types = next;
        }

        return calls.Where((_, call) => !used[call]);
    }

    /// <summary>The largest possible length up to <paramref name="length"/>, or the smallest one.</summary>
    internal int NearestLength(int length)
    {
        return Array.FindLast(lengths, possible => possible <= length) is > 0 and var nearest ? nearest : lengths[0];
    }

    /// <summary>
    /// The call to use when a replay asks for <paramref name="call"/>, which is that one if it is among <paramref name="possible"/>.
    /// After a call before it is gone, it can have the wrong type.
    /// </summary>
    internal int NearestCall(int call, int[] possible)
    {
        if (possible.Contains(call))
        {
            return call;
        }

        // The same call for another type, such as Distinct() for a list of texts instead of numbers.
        var same = Array.FindIndex(possible, other => calls[other].Text.Body == calls[call].Text.Body);
        return same >= 0 ? possible[same] : possible.LastOrDefault(other => other < call, possible[0]);
    }
}