// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>
/// A random chain of calls from <see cref="Strategy.CallChains"/>, such as a LINQ query. Nothing is called until <see cref="Run"/>,
/// so a test can run the same chain on two implementations. <see cref="ToString"/> shows it as C#.
/// </summary>
/// <typeparam name="TStart">What the first call is made on.</typeparam>
/// <typeparam name="TResult">What the last call returns.</typeparam>
public sealed class CallChain<TStart, TResult> : ICallChain
{
    internal CallChain(IReadOnlyList<ChainLink> links)
    {
        Links = links;
    }

    internal IReadOnlyList<ChainLink> Links { get; }

    /// <summary>Makes the calls, the first one on <paramref name="start"/> and each of the others on what the one before it returned.</summary>
    /// <returns>What the last call returned, or <paramref name="start"/> if the chain is empty.</returns>
    public TResult Run(TStart start)
    {
        object? value = start;
        foreach (var link in Links)
        {
            value = link.Run(value);
        }

        return (TResult)value!;
    }

    /// <summary>Returns the calls as C#, such as <c>start.Where(x => x > 3).Count()</c>.</summary>
    public override string ToString()
    {
        ChainWriter writer = new("start");
        writer.Write(Links);
        return writer.ToString();
    }

    void ICallChain.Write(ChainWriter writer)
    {
        writer.Write(Links);
    }
}