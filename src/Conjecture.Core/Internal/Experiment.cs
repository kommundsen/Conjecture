// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Numerics;

namespace Conjecture.Internal;

/// <summary>Where a number is among the other values of its type. <see cref="NumberLine{T}"/> says what the parts mean.</summary>
internal sealed record NumberPosition(BigInteger Value, NumberKind Kind, IReadOnlyList<BigInteger> Units, BigInteger Step);

/// <summary>An argument that a test got: its nodes, its value, and its position if it is a number.</summary>
internal readonly record struct DrawnArgument(int Start, int End, object? Value, NumberPosition? Number)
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
/// Changes a failing example: the arguments in <paramref name="redrawn"/> are drawn again, or become the number at
/// <paramref name="position"/>. It also notes which arguments the test got.
/// </summary>
/// <param name="original">The arguments of the failing example. Only needed for the ones that are drawn again.</param>
/// <param name="redrawn">The indexes of the arguments to change.</param>
/// <param name="position">The number to use, or <see langword="null"/> for a random value.</param>
internal sealed class Experiment(IReadOnlyList<DrawnArgument> original, IReadOnlySet<int> redrawn, BigInteger? position)
{
    private readonly List<DrawnArgument> arguments = [];
    private int argumentStart;
    private bool isPositionUsed;
    private (object Value, NumberPosition Position, int Start, int End)? lastNumber;

    internal IReadOnlyList<DrawnArgument> Arguments => arguments;

    /// <summary>Whether the current argument is drawn again, so that the recorded nodes don't apply.</summary>
    internal bool IsRedrawing { get; private set; }

    internal void StartArgument(int node)
    {
        argumentStart = node;
        lastNumber = null;
        IsRedrawing = redrawn.Contains(arguments.Count);
    }

    /// <summary>Returns the recorded node to go on with, or <see langword="null"/> when the replay is there already.</summary>
    internal int? EndArgument(object? value, int node)
    {
        int? next = IsRedrawing ? original[arguments.Count].End : null;
        IsRedrawing = false;

        // The number that was drawn is only the argument when nothing changed it on the way.
        var number = lastNumber is { } last && last.Start == argumentStart && last.End == node && last.Value.Equals(value) ? last.Position : null;
        arguments.Add(new(argumentStart, node, value, number));
        return next;
    }

    /// <summary>Draws a number with <paramref name="draw"/>, unless this experiment wants another number, and notes its position.</summary>
    internal T DrawNumber<T>(ConjectureData data, NumberLine<T> line, T min, T max, Func<ConjectureData, T> draw)
        where T : notnull
    {
        var start = data.NodeCount;
        var value = IsRedrawing && position is { } wanted ? Take(wanted) : draw(data);
        lastNumber = line.PositionOf(value) is { } found
            ? (value, new(found, line.Kind, line.Units, line.StepAt(found)), start, data.NodeCount)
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
}
