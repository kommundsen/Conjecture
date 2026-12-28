// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>A call that a chain can have.</summary>
/// <param name="Input">What it is made on.</param>
/// <param name="Output">What it returns.</param>
/// <param name="Text">How to show it.</param>
/// <param name="Bind">Draws its arguments.</param>
internal sealed record ChainCall(Type Input, Type Output, CallText Text, Func<ConjectureData, BoundCall> Bind);

/// <summary>A call with its arguments.</summary>
internal readonly record struct BoundCall(Func<object?, object?> Run, object?[] Arguments);

/// <summary>A call in a chain.</summary>
internal readonly record struct ChainLink(CallText Text, BoundCall Call)
{
    internal object? Run(object? input)
    {
        return Call.Run(input);
    }
}

/// <summary>A chain of calls whose types don't matter.</summary>
internal interface ICallChain
{
    /// <summary>Writes the calls behind what <paramref name="writer"/> has so far.</summary>
    void Write(ChainWriter writer);
}