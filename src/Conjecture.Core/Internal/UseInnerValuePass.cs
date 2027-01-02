// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

namespace Conjecture.Internal;

/// <summary>
/// Replaces a value with one of the same kind inside it, such as a term with one of its parts. Removing single nodes rarely does
/// that, because the levels around the inner value have nodes on both sides of it.
/// </summary>
internal sealed class UseInnerValuePass : IShrinkPass
{
    /// <summary>How many choices to correct for a value that moves to a place with other ones.</summary>
    private const int MostCorrections = 8;

    /// <summary>How many missing choices to add to a value that moves further out.</summary>
    private const int MostAddedChoices = 32;

    /// <summary>How many choices the code can leave out at the end of a value.</summary>
    private const int MostChoicesAtAnEnd = 3;

    /// <summary>A node that any draw takes, as its simplest value.</summary>
    private static readonly IRNode Zero = IRNode.ForInteger(0, 0, 0);

    public string PassName => "use_inner_value";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        var failures = 0;
        // From the last one, so that the parts before it stay where they are.
        for (var i = state.Nested.Values.Length - 1; i >= 0; i--)
        {
            if (i < state.Nested.Values.Length && state.Nested.Values[i].Kind is MethodInfo && Around(state.Nested.Values, i) is { } whole)
            {
                progress |= await TryRemove(state, state.Nested.Values[i], whole.End);
            }
        }

        for (var outer = 0; outer < state.Nested.Values.Length; outer++)
        {
            progress |= await TryLowerLevels(state, state.Nested.Values[outer]);
            if (outer >= state.Nested.Values.Length)
            {
                break;
            }

            // From the outside in, because an inner value that still fails can have more levels to remove.
            for (var inner = outer + 1; inner < state.Nested.Values.Length && state.Nested.Values[inner].Start < state.Nested.Values[outer].End;)
            {
                if (state.Nodes.Count > ShrinkHelper.Large && failures == ShrinkHelper.MostFailuresInLarge)
                {
                    return progress;
                }

                if (!Equals(state.Nested.Values[inner].Kind, state.Nested.Values[outer].Kind))
                {
                    inner++;
                }
                else if (await TryReplace(state, state.Nested.Values[outer], state.Nested.Values[inner]))
                {
                    progress = true;
                    failures = 0;
                    inner = outer + 1;
                    if (outer >= state.Nested.Values.Length)
                    {
                        return progress;
                    }
                }
                else
                {
                    inner++;
                    failures++;
                }
            }
        }

        return progress;
    }

    /// <summary>
    /// Leaves out the levels that a value doesn't use. Its deepest parts then have no levels left, and no choice whether to go deeper.
    /// </summary>
    private static async ValueTask<bool> TryLowerLevels(ShrinkState state, ValueSpan value)
    {
        if (!HasNodeForLevels(state.Nodes, value))
        {
            return false;
        }

        ValueSpan[] parts = [.. state.Nested.Values.Where(part => part.Start >= value.Start && part.End <= value.End && Equals(part.Kind, value.Kind))];
        var unused = parts.Min(static part => part.Levels) ?? 0;
        if (unused == 0)
        {
            return false;
        }

        var lowered = WithLevels(state.Nodes, value, value.Levels!.Value - unused);
        HashSet<int> choices = [.. parts.Where(part => part.Levels == unused).Select(static part => part.Start)];
        return await state.TryUpdate([.. lowered.Where((_, i) => !choices.Contains(i))]) || await state.TryUpdate(lowered);
    }

    private async ValueTask<bool> TryReplace(ShrinkState state, ValueSpan outer, ValueSpan inner)
    {
        var nodes = state.Nodes;
        IRNode[] value = [.. nodes.Take(inner.End).Skip(inner.Start)];
        if (inner.Levels is { } levels && HasNodeForLevels(nodes, outer))
        {
            // With as many levels as the inner value had, nothing else in it changes.
            var lowered = WithLevels(nodes, outer, levels);
            if (await state.TryUpdate([.. lowered.Take(outer.Start), .. value, .. nodes.Skip(outer.End)]))
            {
                return true;
            }
        }

        // TryPut corrects the choices in the array that it gets.
        IRNode[] asItWas = [.. value];
        if (await TryPut(state, nodes, outer, value))
        {
            return true;
        }

        // Further out, the strategy can go deeper where it couldn't before, so it asks. The first choice is to end there.
        var ends = state.Nested.Ends[inner.FirstEnd..inner.LastEnd];
        if (ends.Length == 0)
        {
            // Only code can stop before a choice, and built-in strategies say where they end.
            return outer.Kind is MethodInfo
                && (await TryAddChoices(state, nodes, outer, asItWas) || await TryAddAtDeepestEnds(state, nodes, outer, inner, asItWas));
        }

        List<IRNode> withEnds = [.. value];
        for (var i = ends.Length - 1; i >= 0; i--)
        {
            withEnds.Insert(ends[i] - inner.Start, IRNode.ForInteger(0, 0, 0));
        }

        return await TryPut(state, nodes, outer, [.. withEnds]);
    }

    /// <summary>
    /// Tries the example with <paramref name="value"/> in the place of <paramref name="outer"/>. There can be other choices there, such
    /// as fewer variables that a term can use. The simplest ones come first, so the last ones are more likely the same.
    /// </summary>
    private async ValueTask<bool> TryPut(ShrinkState state, IReadOnlyList<IRNode> nodes, ValueSpan outer, IRNode[] value)
    {
        var at = 0;
        for (var correction = 0; correction <= MostCorrections; correction++)
        {
            var used = await state.FindUsedNodes([.. nodes.Take(outer.Start), .. value, .. nodes.Skip(outer.End)], PassName);
            if (used is null)
            {
                return !ReferenceEquals(state.Nodes, nodes);
            }

            while (at < value.Length && outer.Start + at < used.Count && !HasOtherChoices(value[at], used[outer.Start + at]))
            {
                at++;
            }

            if (at == value.Length || outer.Start + at >= used.Count)
            {
                return false;
            }

            var most = used[outer.Start + at].Max;
            var fromEnd = value[at].Max - value[at].Value;
            value[at] = IRNode.ForInteger(most - Math.Min(most, fromEnd), 0, most);
            at++;
        }

        return false;
    }

    /// <summary>
    /// Like <see cref="TryPut"/>, for code that stops at its deepest level before it draws the choice whether to go deeper, such as
    /// <c>depth &gt; 0 &amp;&amp; ctx.Generate(Strategy.Booleans())</c>. Further out it draws it, so it gets the simplest one. That shows
    /// where a draw doesn't match, which can be after the value, because the draws of the value take nodes from what follows.
    /// </summary>
    private async ValueTask<bool> TryAddChoices(ShrinkState state, IReadOnlyList<IRNode> nodes, ValueSpan outer, IRNode[] value)
    {
        List<IRNode> candidate = [.. nodes.Take(outer.Start), .. value, .. nodes.Skip(outer.End)];
        var at = outer.Start;
        for (var added = 0; added < MostAddedChoices; added++)
        {
            // Its own name, because the candidates that TryPut measured are the first ones here.
            var used = await state.FindUsedNodes([.. candidate], "use_inner_value_add");
            if (used is null)
            {
                return !ReferenceEquals(state.Nodes, nodes);
            }

            while (at < candidate.Count && at < used.Count && IsSameDraw(candidate[at], used[at]))
            {
                at++;
            }

            if (at == candidate.Count || at >= used.Count)
            {
                return false;
            }

            var asked = used[at];
            candidate.Insert(at, IRNode.For(asked.Kind, asked.Min, asked.Min, asked.Max));
            at++;
        }

        return false;
    }

    /// <summary>
    /// Leaves out a part of a value, together with the choice to have it. A loop that draws that choice before each part then goes on
    /// with the next one. Code that draws it in an <c>if</c> needs the choice to stay, as its simplest one. A loop with a most number
    /// of parts draws no choice after the last of them, so with one part less it needs one more at the end of the value.
    /// </summary>
    private static async ValueTask<bool> TryRemove(ShrinkState state, ValueSpan part, int wholeEnd)
    {
        var nodes = state.Nodes;
        var choice = part.Start - 1;
        return choice >= 0 && nodes[choice] is { Kind: IRNodeKind.Boolean or IRNodeKind.Integer, Value: > 0 }
            && (await state.TryUpdate([.. nodes.Take(choice), .. nodes.Skip(part.End)])
                || await state.TryUpdate([.. nodes.Take(choice), nodes[choice].WithValue(0), .. nodes.Skip(part.End)])
                || await state.TryUpdate([.. nodes.Take(choice), .. nodes.Take(wholeEnd).Skip(part.End), Zero, .. nodes.Skip(wholeEnd)]));
    }

    /// <summary>
    /// Like <see cref="TryAddChoices"/>, for choices at the end of the deepest parts of a value. Those can't be told from the draws that
    /// come after the part, so all of them get the same number of choices.
    /// </summary>
    private static async ValueTask<bool> TryAddAtDeepestEnds(
        ShrinkState state, IReadOnlyList<IRNode> nodes, ValueSpan outer, ValueSpan inner, IRNode[] value)
    {
        var ends = DeepestEnds(state.Nested.Values, inner);
        for (var count = 1; count <= MostChoicesAtAnEnd; count++)
        {
            List<IRNode> filled = [.. value];
            for (var i = ends.Length - 1; i >= 0; i--)
            {
                filled.InsertRange(ends[i] - inner.Start, Enumerable.Repeat(Zero, count));
            }

            if (await state.TryUpdate([.. nodes.Take(outer.Start), .. filled, .. nodes.Skip(outer.End)]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Where the parts end that have the most values of the same kind around them, in order.</summary>
    private static int[] DeepestEnds(ValueSpan[] values, ValueSpan value)
    {
        ValueSpan[] parts = [.. values.Where(part => part.Start >= value.Start && part.End <= value.End && Equals(part.Kind, value.Kind))];
        int[] depths = [.. parts.Select(part => parts.Count(around => around.Start <= part.Start && around.End >= part.End))];
        var deepest = depths.Max();
        return [.. parts.Where((_, i) => depths[i] == deepest).Select(static part => part.End)];
    }

    /// <summary>Whether the node before a value says how many levels it can have.</summary>
    private static bool HasNodeForLevels(IReadOnlyList<IRNode> nodes, ValueSpan value)
    {
        return value.Levels is { } levels && value.Start > 0 && nodes[value.Start - 1] is { Kind: IRNodeKind.Integer } node && node.Value == (ulong)levels;
    }

    private static IRNode[] WithLevels(IReadOnlyList<IRNode> nodes, ValueSpan value, int levels)
    {
        return ShrinkHelper.Replace(nodes, value.Start - 1, nodes[value.Start - 1].WithValue((ulong)levels));
    }

    /// <summary>The value of the same kind that a value is a part of, if there is one.</summary>
    private static ValueSpan? Around(ValueSpan[] values, int index)
    {
        var part = values[index];
        for (var i = index - 1; i >= 0; i--)
        {
            if (Equals(values[i].Kind, part.Kind) && values[i].End >= part.End)
            {
                return values[i];
            }
        }

        return null;
    }

    private static bool IsSameDraw(IRNode node, IRNode used)
    {
        return node.Kind == used.Kind && node.Min == used.Min && node.Max == used.Max;
    }

    private static bool HasOtherChoices(IRNode node, IRNode used)
    {
        return node.Kind == IRNodeKind.Integer && used.Kind == IRNodeKind.Integer && node.Min == 0 && used.Min == 0 && node.Max != used.Max && node.Max > 0;
    }
}