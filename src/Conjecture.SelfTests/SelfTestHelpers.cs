// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.SelfTests;

internal static class SelfTestHelpers
{
    internal static Status Replay(IReadOnlyList<IRNode> nodes, Action<ConjectureData> predicate)
    {
        var data = ConjectureData.ForRecord(nodes);
        try
        {
            predicate(data);
            return Status.Valid;
        }
        catch (UnsatisfiedAssumptionException)
        {
            return Status.Invalid;
        }
        catch (InvalidOperationException) when (data.Status == Status.Overrun)
        {
            return Status.Overrun;
        }
        catch
        {
            return Status.Interesting;
        }
    }

    internal static bool IsLexicographicallyLeq(IReadOnlyList<IRNode> a, IReadOnlyList<IRNode> b)
    {
        var minLen = Math.Min(a.Count, b.Count);
        for (var i = 0; i < minLen; i++)
        {
            if (a[i].Value < b[i].Value)
            {
                return true;
            }

            if (a[i].Value > b[i].Value)
            {
                return false;
            }
        }
        return a.Count <= b.Count;
    }

    /// <summary>The result, or <see langword="null"/> if the filters of a strategy rejected too much.</summary>
    internal static async Task<TestRunResult?> Catching(this Task<TestRunResult> run)
    {
        try
        {
            return await run;
        }
        catch (ConjectureException)
        {
            return null;
        }
    }
}