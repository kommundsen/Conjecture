// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Generates a member that can contain the type it is in. Shrinks toward the shortest way to end the value.</summary>
/// <param name="strategy">Gives the strategy for a value that can go deeper. A function, because that strategy needs this one.</param>
/// <param name="end">Gives the strategy for a value that ends as soon as it can.</param>
internal sealed class NestedStrategy<T>(Func<Strategy<T>> strategy, Func<Strategy<T>> end) : Strategy<T>
{
    private readonly Lazy<Strategy<T>> strategy = new(strategy);
    private readonly Lazy<Strategy<T>> end = new(end);

    internal override T Generate(ConjectureData data)
    {
        var start = data.StartValue();
        var value = GenerateValue(data);
        data.EndValue(start, typeof(NestedStrategy<T>));
        return value;
    }

    private T GenerateValue(ConjectureData data)
    {
        if (Nesting.Depth >= Nesting.MaxDepth)
        {
            data.NoteEnd();
            return end.Value.Generate(data);
        }

        if (data.NextInteger(0, 1) == 0)
        {
            return end.Value.Generate(data);
        }

        Nesting.Depth++;
        try
        {
            return strategy.Value.Generate(data);
        }
        finally
        {
            Nesting.Depth--;
        }
    }
}

/// <summary>Looks its strategy up when it generates the first value.</summary>
internal sealed class LazyStrategy<T>(Func<Strategy<T>> strategy) : Strategy<T>
{
    private readonly Lazy<Strategy<T>> strategy = new(strategy);

    internal override T Generate(ConjectureData data)
    {
        return strategy.Value.Generate(data);
    }
}

/// <summary>How deep the current value is. All types share it, because types that contain each other would multiply their depths.</summary>
internal static class Nesting
{
    internal const int MaxDepth = 5;

    [ThreadStatic]
    internal static int Depth;
}