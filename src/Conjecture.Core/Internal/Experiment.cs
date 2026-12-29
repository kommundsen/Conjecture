// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Numerics;

namespace Conjecture.Internal;

/// <summary>
/// Where a number is among the other values of its type. <see cref="NumberLine{T}"/> says what the parts mean.
/// The lowest and highest one are those that the strategy can make.
/// </summary>
internal sealed record NumberPosition(
    BigInteger Value, NumberKind Kind, IReadOnlyList<BigInteger> Units, BigInteger Step, bool IsLowest, bool IsHighest);

/// <summary>An argument that a test got, or a part of one: its nodes, its value, and its position if it is a number.</summary>
/// <param name="Path">The index of the argument, and those of the parts in it, such as <c>0.2</c>.</param>
/// <param name="Start">The first node.</param>
/// <param name="End">The node after the last one.</param>
/// <param name="Value">The value.</param>
/// <param name="Number">Where the value is among other numbers.</param>
/// <param name="Parts">What the value was made of, in the order in which it was drawn.</param>
/// <param name="Members">What the value has at any depth, with names. That is usually the same as <paramref name="Parts"/>, but in any order.</param>
/// <param name="Names">The names of the items, if the argument is a tuple.</param>
internal readonly record struct DrawnArgument(
    string Path,
    int Start,
    int End,
    object? Value,
    NumberPosition? Number,
    IReadOnlyList<DrawnArgument> Parts,
    IReadOnlyList<NestedPart> Members,
    TupleNames? Names = null)
{
    // Read right away, because the test may change a collection.
    internal int? Size { get; } = Value switch
    {
        string text => text.Length,
        ICollection items => items.Count,
        _ => null,
    };
}

/// <summary>
/// Changes a failing example: the arguments and parts in <paramref name="redrawn"/> are drawn again, or become the number at
/// <paramref name="position"/>. It also notes which arguments the test got.
/// </summary>
/// <param name="redrawn">The <see cref="DrawnArgument.Path"/> of what to change, with the node after it in the failing example.</param>
/// <param name="position">The number to use, or <see langword="null"/> for a random value.</param>
/// <param name="simplestAfter">
/// The first number to draw, such as the size of a list, when all later ones become as simple as they can be. <see langword="null"/> for random ones.
/// </param>
internal sealed class Experiment(IReadOnlyDictionary<string, int> redrawn, BigInteger? position, ulong? simplestAfter = null)
{
    private readonly List<DrawnArgument> arguments = [];
    private readonly HashSet<string> done = [];
    private string path = "";
    private int argumentStart;
    private List<DrawnArgument>? parts;
    private bool isPositionUsed;
    private readonly bool drawsSimplest = simplestAfter is not null;
    private ulong? first = simplestAfter;
    private (object Value, NumberPosition Position, int Start, int End)? lastNumber;
    private (object Value, IReadOnlyList<DrawnArgument> Parts, int Start, int End)? lastObject;

    internal IReadOnlyList<DrawnArgument> Arguments => arguments;

    /// <summary>Whether the current argument is drawn again, so that the recorded nodes don't apply.</summary>
    internal bool IsRedrawing { get; private set; }

    /// <summary>Returns the number to draw, or <see langword="null"/> for a random one.</summary>
    internal ulong? Choose(ulong min, ulong max)
    {
        if (!drawsSimplest)
        {
            return null;
        }

        var value = Math.Clamp(first ?? min, min, max);
        first = null;
        return value;
    }

    internal void StartArgument(int node)
    {
        argumentStart = node;
        lastNumber = null;
        lastObject = null;
        parts = null;
        path = $"{arguments.Count}";
        IsRedrawing = redrawn.ContainsKey(path);
    }

    /// <summary>Returns the recorded node to go on with, or <see langword="null"/> when the replay is there already.</summary>
    internal int? EndArgument(object? value, TupleNames? names, int node)
    {
        int? next = IsRedrawing ? redrawn[path] : null;
        IsRedrawing = false;
        arguments.Add(Describe(value, argumentStart, node) with { Names = names });
        return next;
    }

    /// <summary>Makes a value from parts that <see cref="DrawPart"/> draws.</summary>
    internal T DrawObject<T>(ConjectureData data, Func<T> make)
    {
        var start = data.NodeCount;
        var outer = parts;
        List<DrawnArgument> own = [];
        parts = own;
        try
        {
            var value = make();
            lastObject = value is null ? null : (value, own, start, data.NodeCount);
            return value;
        }
        finally
        {
            parts = outer;
        }
    }

    internal T DrawPart<T>(ConjectureData data, Func<ConjectureData, T> draw)
    {
        if (parts is not { } siblings)
        {
            return draw(data);
        }

        var outer = path;
        var start = data.NodeCount;
        path = $"{path}.{siblings.Count}";
        var isTarget = !IsRedrawing && redrawn.ContainsKey(path);

        // The strategy didn't like the object with this value, and wants another one.
        if (isTarget && !done.Add(path))
        {
            path = outer;
            throw new UnsatisfiedAssumptionException();
        }

        try
        {
            IsRedrawing |= isTarget;
            var value = draw(data);
            if (isTarget)
            {
                data.MoveTo(redrawn[path]);
            }

            siblings.Add(Describe(value, start, data.NodeCount));
            return value;
        }
        finally
        {
            IsRedrawing &= !isTarget;
            path = outer;
        }
    }

    /// <summary>Draws a number with <paramref name="draw"/>, unless this experiment wants another number, and notes its position.</summary>
    internal T DrawNumber<T>(ConjectureData data, NumberLine<T> line, T min, T max, Func<ConjectureData, T> draw)
        where T : notnull
    {
        var start = data.NodeCount;
        var value = IsRedrawing && position is { } wanted ? Take(wanted) : draw(data);
        lastNumber = line.PositionOf(value) is { } found
            ? (value, new(found, line.Kind, line.Units, line.StepAt(found), found == line.PositionOf(min), found == line.PositionOf(max)), start, data.NodeCount)
            : null;
        return value;

        T Take(BigInteger wanted)
        {
            // A strategy that asks for a second number didn't like this one, and a value outside of the limits can't occur.
            if (isPositionUsed || wanted < line.PositionOf(min) || wanted > line.PositionOf(max))
            {
                throw new UnsatisfiedAssumptionException();
            }

            isPositionUsed = true;
            return line.At(wanted);
        }
    }

    private DrawnArgument Describe(object? value, int start, int end)
    {
        // What was drawn last is only the argument when nothing changed it on the way.
        var number = lastNumber is { } n && n.Start == start && n.End == end && n.Value.Equals(value) ? n.Position : null;
        var own = lastObject is { } o && o.Start == start && o.End == end && IsSame(o.Value, value) ? o.Parts : [];

        // Read right away, because the test may change the object.
        return new(path, start, end, value, number, own, own.Count > 0 ? ValueParts.AllOf(value) : []);
    }

    // Doesn't call the Equals of a class, which can be wrong or slow.
    internal static bool IsSame(object? first, object? second)
    {
        return ReferenceEquals(first, second)
            || (first is ValueType or string && first.GetType() == second?.GetType() && first.Equals(second));
    }
}