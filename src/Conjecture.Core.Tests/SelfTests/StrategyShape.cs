// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.SelfTests;

/// <summary>Describes a strategy, so that a property can generate the strategy itself. Its text says what it was made of.</summary>
public sealed record StrategyShape(StrategyKind Kind, int A, int B, StrategyShape[] Parts)
{
    private int Low => Math.Min(A, B);

    private int High => Math.Max(A, B);

    private int MinSize => Math.Abs(A) % 4;

    private int MaxSize => MinSize + (Math.Abs(B) % 6);

    public Strategy<object> Make()
    {
        return Kind switch
        {
            StrategyKind.Integer => Boxed(Strategy.Integers(Low, High)),
            StrategyKind.Text => Boxed(Strategy.Strings(MinSize, MaxSize)),
            StrategyKind.Double => Boxed(Strategy.Doubles()),
            StrategyKind.Boolean => Boxed(Strategy.Booleans()),
            StrategyKind.Decimal => Boxed(Strategy.Decimals(Low, High)),
            StrategyKind.Date => Boxed(Strategy.DateTimes()),
            StrategyKind.DistinctList => Boxed(Strategy.Lists(Strategy.Integers(0, 5 + (MaxSize * 20)), static x => x, 0, MaxSize)),
            StrategyKind.List => Boxed(Strategy.Lists(Parts[0].Make(), MinSize, MaxSize)),
            StrategyKind.Dictionary => Boxed(Strategy.Dictionaries(Strategy.Integers(Low, High), Parts[0].Make(), 0, 1)),
            StrategyKind.Choice => Strategy.OneOf(Parts.Select(static part => part.Make()).ToArray()),
            StrategyKind.Pair => Boxed(Strategy.Tuples(Parts[0].Make(), Parts[^1].Make())),
            StrategyKind.Dependent => Boxed(Parts[0].Make().SelectMany(x => Strategy.Lists(Parts[^1].Make(), 0, ValueDisplay.Format(x).Length % 5))),
            StrategyKind.Filtered => Parts[0].Make().Where(static x => ValueDisplay.Format(x).Length % 3 != 0),
            StrategyKind.Recursive => Strategy.Recursive(Parts[0].Make(), static self => Boxed(Strategy.Lists(self, 0, 3)), 1 + (MaxSize % 3)),
            _ => throw new InvalidOperationException($"Unknown kind {Kind}."),
        };
    }

    public override string ToString()
    {
        return $"{Kind}({A}, {B})[{string.Join(", ", (object[])Parts)}]";
    }

    private static Strategy<object> Boxed<T>(Strategy<T> strategy)
    {
        return strategy.Select(static x => (object)x!);
    }
}

public enum StrategyKind
{
    // Without parts.
    Integer,
    Text,
    Double,
    Boolean,
    Decimal,
    Date,
    DistinctList,

    // With parts.
    List,
    Dictionary,
    Choice,
    Pair,
    Dependent,
    Filtered,
    Recursive,
}

public sealed class StrategyShapes : IStrategyProvider<StrategyShape>
{
    private static readonly Strategy<int> Limits = Strategy.Integers(-50, 50);

    public Strategy<StrategyShape> Create()
    {
        return Strategy.Recursive(
            Shapes(StrategyKind.Integer, StrategyKind.DistinctList, Strategy.Constant(Array.Empty<StrategyShape>())),
            static self => Shapes(StrategyKind.List, StrategyKind.Recursive, Strategy.Arrays(self, 1, 3)),
            3);
    }

    private static Strategy<StrategyShape> Shapes(StrategyKind first, StrategyKind last, Strategy<StrategyShape[]> parts)
    {
        return Strategy.Compose(c => new StrategyShape(
            (StrategyKind)c.Generate(Strategy.Integers((int)first, (int)last)), c.Generate(Limits), c.Generate(Limits), c.Generate(parts)));
    }
}