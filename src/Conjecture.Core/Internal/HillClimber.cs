// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture.Internal;

/// <summary>
/// Looks for an example with a higher score, by changing one drawn number at a time.
/// </summary>
internal sealed class HillClimber(
    IReadOnlyList<IRNode> nodes,
    double score,
    string label,
    Func<IReadOnlyList<IRNode>, Task<(Status, IReadOnlyDictionary<string, double>)>> evaluate,
    IRandom? rng = null,
    ILogger? logger = null)
{
    // About three digits.
    private const double FloatPrecision = 1.0 / 1024;

    private readonly ILogger log = logger ?? NullLogger.Instance;

    /// <summary>The best example so far.</summary>
    internal IReadOnlyList<IRNode> Nodes { get; private set; } = nodes;

    /// <summary>The score of <see cref="Nodes"/>.</summary>
    internal double Score { get; private set; } = score;

    internal static async Task<(IReadOnlyList<IRNode> Nodes, double Score)> Climb(
        IReadOnlyList<IRNode> nodes,
        double currentScore,
        string label,
        Func<IReadOnlyList<IRNode>, Task<(Status, IReadOnlyDictionary<string, double>)>> evaluate,
        int budget,
        IRandom? rng = null,
        ILogger? logger = null)
    {
        HillClimber climber = new(nodes, currentScore, label, evaluate, rng, logger);
        await using var attempts = climber.Climb().GetAsyncEnumerator();
        for (var i = 0; i < budget && await attempts.MoveNextAsync(); i++)
        {
        }

        return (climber.Nodes, climber.Score);
    }

    /// <summary>
    /// Tries one candidate for each element, which says if the score improved. The caller stops when it has seen enough.
    /// Ends by itself only when nothing is left to try.
    /// </summary>
    internal async IAsyncEnumerable<bool> Climb()
    {
        if (!Nodes.Any(static node => node.IsIntegerLike))
        {
            yield break;
        }

        while (true)
        {
            var before = Score;
            for (var i = 0; i < Nodes.Count; i++)
            {
                if (!Nodes[i].IsIntegerLike)
                {
                    continue;
                }

                var start = Score;
                await foreach (var improved in Move(i, up: true))
                {
                    yield return improved;
                }

                if (Score == start)
                {
                    await foreach (var improved in Move(i, up: false))
                    {
                        yield return improved;
                    }
                }
            }

            if (Score > before)
            {
                continue;
            }

            // No small change helps, so try random ones.
            if (rng is null)
            {
                yield break;
            }

            while (Score <= before)
            {
                yield return await Improves(Perturb(Nodes, rng));
            }
        }
    }

    /// <summary>Moves one number in one direction. The steps double until one doesn't help, and then get smaller again.</summary>
    private async IAsyncEnumerable<bool> Move(int index, bool up)
    {
        var (step, smallest) = FirstStep(Nodes[index]);
        var grows = true;
        while (step >= smallest && MoveBy(Nodes[index], step, up) is { } moved)
        {
            var improved = await Improves(Replace(Nodes, index, moved));
            yield return improved;

            grows &= improved;
            step = grows ? step * 2 : step / 2;
        }
    }

    private static (double Step, double Smallest) FirstStep(IRNode node)
    {
        if (!FloatNode.Is(node))
        {
            // Numbers count 0, -1, 1, -2, 2, ... when they have two sides. A step of 1 then only changes the sign, but one of 2 goes on to the next number.
            return (node.Kind == IRNodeKind.Integer ? 2 : 1, 1);
        }

        // Large enough to change a number of this size, also when the score loses some digits.
        var step = Math.Max(1, Math.Abs(FloatNode.Read(node)) * FloatPrecision);
        return (step, step * FloatPrecision);
    }

    /// <summary>Returns <see langword="null"/> when the number can't go further in this direction.</summary>
    private static IRNode? MoveBy(IRNode node, double step, bool up)
    {
        if (FloatNode.Is(node))
        {
            var number = FloatNode.Read(node) + (up ? step : -step);
            return double.IsFinite(number) ? FloatNode.Write(node, number) : null;
        }

        var room = up ? node.Max - node.Value : node.Value - node.Min;
        var distance = step < room ? (ulong)step : room;
        return distance == 0 ? null : node.WithValue(up ? node.Value + distance : node.Value - distance);
    }

    private async Task<bool> Improves(IReadOnlyList<IRNode> candidate)
    {
        var (status, observations) = await evaluate(candidate);
        if (status != Status.Valid || !observations.TryGetValue(label, out var score) || score <= Score)
        {
            return false;
        }

        Nodes = candidate;
        Score = score;
        Log.TargetingStepImproved(log, label, score);
        return true;
    }

    private static List<IRNode> Perturb(IReadOnlyList<IRNode> nodes, IRandom rng)
    {
        var integerLikeIndices = new List<int>();
        for (var i = 0; i < nodes.Count; i++)
        {
            if (nodes[i].IsIntegerLike)
            {
                integerLikeIndices.Add(i);
            }
        }

        if (integerLikeIndices.Count == 0)
        {
            return nodes.ToList();
        }

        var count = (int)(rng.NextUInt64() % (ulong)Math.Min(3, integerLikeIndices.Count)) + 1;
        var result = nodes.ToList();

        for (var p = 0; p < count; p++)
        {
            var idx = integerLikeIndices[(int)(rng.NextUInt64() % (ulong)integerLikeIndices.Count)];
            var node = result[idx];
            result[idx] = node.WithValue(RandomInRange(rng, node.Min, node.Max));
        }

        return result;
    }

    private static ulong RandomInRange(IRandom rng, ulong min, ulong max)
    {
        var range = max - min;
        return range == ulong.MaxValue ? rng.NextUInt64() : min + rng.NextUInt64() % (range + 1);
    }

    private static List<IRNode> Replace(IReadOnlyList<IRNode> nodes, int index, IRNode node)
    {
        var result = nodes.ToList();
        result[index] = node;
        return result;
    }
}