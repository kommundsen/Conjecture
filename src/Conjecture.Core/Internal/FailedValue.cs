// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

namespace Conjecture.Internal;

/// <summary>What a failure message shows for a value whose generation is what failed.</summary>
internal sealed class FailedValue(Func<string> format)
{
    private static readonly ConditionalWeakTable<Exception, FailedValue> ByFailure = [];

    /// <summary>Remembers how to show the value that <paramref name="failure"/> kept from being generated.</summary>
    internal static void Add(Exception failure, Func<string> format)
    {
        ByFailure.AddOrUpdate(failure, new(format));
    }

    /// <summary>
    /// Generates the values of a failing example again. If one of them can't be generated, it is a
    /// <see cref="FailedValue"/>, and the ones after it are left out.
    /// </summary>
    internal static List<(string Name, object Value)> Replay(
        IReadOnlyList<IRNode> nodes, IEnumerable<(string Name, Func<ConjectureData, object?> Generate)> parameters)
    {
        var data = ConjectureData.ForMessage(nodes);
        var assertions = NUnitAssertions.Failed;
        var assertionCount = assertions?.Count ?? 0;
        List<(string Name, object Value)> values = [];
        foreach ((var name, var generate) in parameters)
        {
            try
            {
                values.Add((name, generate(data)!));
            }
            catch (Exception ex)
            {
                NUnitAssertions.TakeBack(assertions, assertionCount);
                values.Add((name, ByFailure.TryGetValue(ex, out var known) ? known : new(() => $"<{ex.GetType().Name}>")));
                break;
            }
        }

        return values;
    }

    public override string ToString()
    {
        return format();
    }
}
