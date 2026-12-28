// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Draws the number of calls first and then calls that fit, so that calls that end a chain don't make most chains short.</summary>
internal sealed class CallChainStrategy<TStart, TResult> : Strategy<CallChain<TStart, TResult>>
{
    private readonly IReadOnlyList<ChainCall> calls;
    private readonly CallGraph graph;
    private readonly int minCalls;
    private readonly int maxCalls;

    internal CallChainStrategy(Action<CallChainConfiguration> configure, int minCalls, int maxCalls)
    {
        CallChainConfiguration configuration = new();
        configure(configuration);
        calls = [.. configuration.Calls];
        this.minCalls = minCalls;
        this.maxCalls = maxCalls;
        graph = new(typeof(TStart), typeof(TResult), calls, minCalls, maxCalls);
        if (graph.Lengths.Count == 0)
        {
            throw new ArgumentException(
                $"No chain of {minCalls} to {maxCalls} calls starts with {TypeName.Of(typeof(TStart))} and ends with {TypeName.Of(typeof(TResult))}.",
                nameof(configure));
        }

        // Otherwise the test would pass without ever making them.
        if (graph.FindUnused().ToArray() is { Length: > 0 } unused)
        {
            throw new ArgumentException(
                $"No chain can have {string.Join(" or ", unused.Select(static call => $"\"{call.Text.Source}\""))}. A call needs one before it that returns "
                    + $"{string.Join(" or ", unused.Select(static call => TypeName.Of(call.Input)).Distinct())}, and at most {maxCalls} calls "
                    + $"from {TypeName.Of(typeof(TStart))} to {TypeName.Of(typeof(TResult))}.",
                nameof(configure));
        }
    }

    internal override CallChain<TStart, TResult> Generate(ConjectureData data)
    {
        var length = DrawLength(data);
        var starts = data.StartCollection(length);
        var links = new ChainLink[length];
        var type = graph.Start;
        for (var i = 0; i < length; i++)
        {
            data.InsertCommandStart();
            var call = DrawCall(data, [.. graph.CallsFor(type, length - i)]);
            links[i] = new(calls[call].Text, calls[call].Bind(data));
            type = graph.OutputOf(call);
            data.EndElement(starts, i);
        }

        data.EndCollection(starts, length);
        return new(links);
    }

    private int DrawLength(ConjectureData data)
    {
        ulong? chosen = data.Random is { } random ? (ulong)graph.Lengths[random.Below(graph.Lengths.Count)] : null;
        var drawn = (int)data.NextInteger((ulong)minCalls, (ulong)maxCalls, chosen);
        var length = graph.NearestLength(drawn);
        if (length != drawn)
        {
            data.ReplaceInteger(data.NodeCount - 1, (ulong)length);
        }

        return length;
    }

    /// <summary>The node is the index among all calls and not among the possible ones, so that it means the same after shrinking removed a call.</summary>
    private int DrawCall(ConjectureData data, int[] possible)
    {
        ulong? chosen = data.Random is { } random ? (ulong)possible[random.Below(possible.Length)] : null;
        var drawn = (int)data.NextInteger(0, (ulong)calls.Count - 1, chosen);
        var call = graph.NearestCall(drawn, possible);
        if (call != drawn)
        {
            data.ReplaceInteger(data.NodeCount - 1, (ulong)call);
        }

        return call;
    }
}