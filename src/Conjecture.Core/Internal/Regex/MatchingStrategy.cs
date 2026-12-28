// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Conjecture.Internal;

internal sealed class MatchingStrategy(
    RegexNode root,
    Regex regex,
    RegexOptions regexOptions,
    UnicodeCoverage coverage) : Strategy<string>
{
    private const int MaxAttempts = 50;

    private static readonly Strategy<string> Neighbours = Conjecture.Strategy.ElementOf(["a", " ", "\n", ""]);

    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(1);

    // Some patterns take .NET forever to find out that a text doesn't match.
    private readonly Regex checker = regex.MatchTimeout == Regex.InfiniteMatchTimeout
        ? new(regex.ToString(), regex.Options & ~RegexOptions.Compiled, CheckTimeout)
        : regex;

    private readonly bool ignoreCase = (regexOptions & RegexOptions.IgnoreCase) != 0;
    private readonly bool hasLookaround = ContainsLookaround(root);
    private readonly RegexCharacters characters = new(regexOptions, coverage);

    /// <summary>How to find text for lookarounds.</summary>
    private enum LookaroundWay
    {
        /// <summary>Only the characters that a lookaround needs, somewhere in the text.</summary>
        Characters,

        /// <summary>The text of the lookaround replaces the text next to it.</summary>
        LookaroundOnTop,

        /// <summary>The text next to the lookaround replaces the text of the lookaround.</summary>
        LookaroundBelow,
    }

    private static bool ContainsLookaround(RegexNode node)
    {
        return node switch
        {
            LookaroundAssertion => true,
            Sequence seq => ContainsLookaroundInList(seq.Items),
            Alternation alt => ContainsLookaroundInList(alt.Arms),
            Group grp => ContainsLookaround(grp.Inner),
            Quantifier q => ContainsLookaround(q.Inner),
            Conditional choice => ContainsLookaround(choice.Yes) || ContainsLookaround(choice.No),
            _ => false,
        };
    }

    private static bool ContainsLookaroundInList(IReadOnlyList<RegexNode> items)
    {
        foreach (var item in items)
        {
            if (ContainsLookaround(item))
            {
                return true;
            }
        }

        return false;
    }

    internal override string Generate(ConjectureData data)
    {
        return data.DrawObject(() => Find(data));
    }

    // Not in Compose, because that would try again after this gives up.
    private string Find(ConjectureData data)
    {
        GenerationContext ctx = new(data);
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            // Each way finds text for other patterns, so take turns. Most patterns match at the first attempt.
            var way = hasLookaround ? (LookaroundWay)(attempt % 3) : LookaroundWay.Characters;
            StringBuilder sb = new();
            GenerateNode(ctx, root, sb, [], [], way);
            if (attempt % 6 >= 3)
            {
                // Such as \b, which needs a letter next to it.
                sb.Insert(0, ctx.Generate(Neighbours)).Append(ctx.Generate(Neighbours));
            }

            var candidate = sb.ToString();
            try
            {
                if (checker.IsMatch(candidate))
                {
                    return candidate;
                }
            }
            catch (RegexMatchTimeoutException)
            {
                // The next one would probably take as long.
                break;
            }
        }

        throw data.Reject("Couldn't find a string that matches the pattern.");
    }

    private void GenerateNode(
        IGenerationContext ctx,
        RegexNode node,
        StringBuilder sb,
        Dictionary<int, string> captures,
        Dictionary<string, string> namedCaptures,
        LookaroundWay way)
    {
        switch (node)
        {
            case Literal lit:
                GenerateLiteral(ctx, lit.Ch, sb);
                break;

            case CharClass or Dot or UnicodeCategory or WithOptions:
                sb.Append(CharRangeHelpers.SampleFromRanges(characters.For(node), ctx));
                break;

            case Quantifier q:
                GenerateQuantifier(ctx, q, sb, captures, namedCaptures, way);
                break;

            case Alternation alt:
                {
                    var idx = ctx.Generate(Conjecture.Strategy.Integers<int>(0, alt.Arms.Count - 1));
                    GenerateNode(ctx, alt.Arms[idx], sb, captures, namedCaptures, way);
                    break;
                }

            case Conditional choice:
                GenerateNode(ctx, RegexNodeGenerator.Matches(ctx, choice, captures) ? choice.Yes : choice.No, sb, captures, namedCaptures, way);
                break;

            case Sequence seq:
                GenerateSequence(ctx, seq, sb, captures, namedCaptures, way);
                break;

            case Group grp:
                {
                    var startPos = sb.Length;
                    GenerateNode(ctx, grp.Inner, sb, captures, namedCaptures, way);
                    var captured = sb.ToString(startPos, sb.Length - startPos);
                    if (grp.CaptureIndex.HasValue)
                    {
                        captures[grp.CaptureIndex.Value] = captured;
                    }

                    if (grp.Name is not null)
                    {
                        namedCaptures[grp.Name] = captured;
                    }

                    break;
                }

            case Anchor:
                // Anchors produce no output; the match validator checks position.
                break;

            case Backreference br:
                sb.Append(captures.TryGetValue(br.Index, out var text) ? text : string.Empty);
                break;

            case NamedBackreference nbr:
                sb.Append(namedCaptures.TryGetValue(nbr.Name, out var namedText) ? namedText : string.Empty);
                break;

            case LookaroundAssertion lookaround:
                GenerateSequence(ctx, new([lookaround]), sb, captures, namedCaptures, way);
                break;

            default:
                throw new NotSupportedException($"Unsupported node type: {node.GetType().Name}");
        }
    }

    private void GenerateSequence(
        IGenerationContext ctx,
        Sequence seq,
        StringBuilder sb,
        Dictionary<int, string> captures,
        Dictionary<string, string> namedCaptures,
        LookaroundWay way)
    {
        if (way != LookaroundWay.Characters)
        {
            GenerateOverlapping(ctx, seq.Items, 0, sb, captures, namedCaptures, way);
            return;
        }

        LookaroundStrategy.AnalyzeSequence(
            seq.Items,
            out var positiveReqs,
            out var negativeFirstCharForbidden,
            out var skipBody);

        // Emit any positive-lookbehind prefixes so IsMatch can find the required preceding char.
        foreach (var item in seq.Items)
        {
            if (item is LookaroundAssertion { IsAhead: false, IsPositive: true } posLb)
            {
                var reqs = CharRequirementExtractor.ExtractRequired(posLb.Inner);
                if (reqs.Count > 0)
                {
                    // Prepend a char that satisfies the lookbehind requirement.
                    var prefix = CharRangeHelpers.SampleFromRanges(characters.Simplest(reqs), ctx);
                    sb.Append(prefix);
                }

                break; // Only one lookbehind prefix needed.
            }
        }

        // Collect negative-lookahead forbidden-first-char constraints.
        List<CharRange> combinedForbidden = [];
        foreach (var forbidden in negativeFirstCharForbidden)
        {
            foreach (var r in forbidden)
            {
                combinedForbidden.Add(r);
            }
        }

        var firstCharConstrained = combinedForbidden.Count > 0;
        var firstBodyChar = firstCharConstrained;

        if (skipBody)
        {
            // (?![\s\S]) — impossible lookahead: produce empty string.
            return;
        }

        // Normal path: emit body nodes, applying first-char constraint where needed.
        var bodyStart = sb.Length;
        foreach (var item in seq.Items)
        {
            if (item is LookaroundAssertion)
            {
                // Already processed above; skip generation.
                continue;
            }

            if (firstBodyChar && sb.Length == bodyStart)
            {
                // Intercept the first char-producing node to apply the forbidden constraint.
                firstBodyChar = false;
                GenerateNodeWithForbiddenFirst(ctx, item, sb, captures, namedCaptures, way, combinedForbidden);
            }
            else
            {
                GenerateNode(ctx, item, sb, captures, namedCaptures, way);
            }
        }

        // Post-process: splice in any missing required chars for positive lookaheads.
        if (positiveReqs.Count > 0)
        {
            LookaroundStrategy.SatisfyPositiveRequirements(ctx, characters, sb, positiveReqs, firstCharConstrained);
        }
    }

    /// <summary>Generates the whole text of each positive lookaround too, on top of the text next to it.</summary>
    private void GenerateOverlapping(
        IGenerationContext ctx,
        IReadOnlyList<RegexNode> items,
        int first,
        StringBuilder sb,
        Dictionary<int, string> captures,
        Dictionary<string, string> namedCaptures,
        LookaroundWay way)
    {
        var start = sb.Length;
        for (var i = first; i < items.Count; i++)
        {
            if (items[i] is not LookaroundAssertion lookaround)
            {
                GenerateNode(ctx, items[i], sb, captures, namedCaptures, way);
                continue;
            }

            if (!lookaround.IsPositive)
            {
                continue;
            }

            StringBuilder looked = new();
            GenerateNode(ctx, lookaround.Inner, looked, captures, namedCaptures, way);
            if (!lookaround.IsAhead)
            {
                // The end of the text so far, or all of it at the start.
                if (way == LookaroundWay.LookaroundOnTop)
                {
                    sb.Length -= Math.Min(looked.Length, sb.Length - start);
                }

                if (way == LookaroundWay.LookaroundOnTop || sb.Length == 0)
                {
                    sb.Append(looked);
                }

                continue;
            }

            StringBuilder rest = new();
            GenerateOverlapping(ctx, items, i + 1, rest, captures, namedCaptures, way);
            (var top, var below) = way == LookaroundWay.LookaroundOnTop ? (looked, rest) : (rest, looked);
            sb.Append(top).Append(below, Math.Min(top.Length, below.Length), Math.Max(0, below.Length - top.Length));
            return;
        }
    }

    /// <summary>
    /// Generates a node that must not begin with a char in <paramref name="forbidden"/>.
    /// Applies only to the first character-producing leaf of the node.
    /// </summary>
    private void GenerateNodeWithForbiddenFirst(
        IGenerationContext ctx,
        RegexNode node,
        StringBuilder sb,
        Dictionary<int, string> captures,
        Dictionary<string, string> namedCaptures,
        LookaroundWay way,
        List<CharRange> forbidden)
    {
        switch (node)
        {
            case CharClass cc:
                GenerateCharClassExcluding(ctx, cc, sb, forbidden);
                break;

            case Quantifier q when q.Min >= 1:
                // The first iteration of the quantifier must obey the constraint.
                GenerateNodeWithForbiddenFirst(ctx, q.Inner, sb, captures, namedCaptures, way, forbidden);
                // Remaining repetitions are unconstrained.
                var maxCount = q.Max ?? (q.Min + 16);
                var count = ctx.Generate(Conjecture.Strategy.Integers<int>(q.Min, maxCount));
                for (var i = 1; i < count; i++)
                {
                    GenerateNode(ctx, q.Inner, sb, captures, namedCaptures, way);
                }

                break;

            case Group grp:
                {
                    var startPos = sb.Length;
                    GenerateNodeWithForbiddenFirst(ctx, grp.Inner, sb, captures, namedCaptures, way, forbidden);
                    var captured = sb.ToString(startPos, sb.Length - startPos);
                    if (grp.CaptureIndex.HasValue)
                    {
                        captures[grp.CaptureIndex.Value] = captured;
                    }

                    if (grp.Name is not null)
                    {
                        namedCaptures[grp.Name] = captured;
                    }

                    break;
                }

            case Alternation alt:
                {
                    var idx = ctx.Generate(Conjecture.Strategy.Integers<int>(0, alt.Arms.Count - 1));
                    var chosenArm = alt.Arms[idx];
                    // Recurse into the chosen arm with the forbidden constraint on its first node.
                    if (chosenArm is Sequence armSeq && armSeq.Items.Count > 0)
                    {
                        GenerateNodeWithForbiddenFirst(ctx, armSeq.Items[0], sb, captures, namedCaptures, way, forbidden);
                        for (var i = 1; i < armSeq.Items.Count; i++)
                        {
                            GenerateNode(ctx, armSeq.Items[i], sb, captures, namedCaptures, way);
                        }
                    }
                    else
                    {
                        GenerateNodeWithForbiddenFirst(ctx, chosenArm, sb, captures, namedCaptures, way, forbidden);
                    }

                    break;
                }

            case Literal lit:
                // If literal char is in the forbidden set, emit it anyway (unresolvable contradiction).
                GenerateLiteral(ctx, lit.Ch, sb);
                break;

            default:
                // Fall back to unconstrained generation for other node types.
                GenerateNode(ctx, node, sb, captures, namedCaptures, way);
                break;
        }
    }

    private void GenerateCharClassExcluding(
        IGenerationContext ctx,
        CharClass cc,
        StringBuilder sb,
        List<CharRange> forbidden)
    {
        var allowed = characters.For(cc);
        var filtered = LookaroundStrategy.ExcludeForbidden(allowed, forbidden);
        if (filtered.Count == 0)
        {
            // No valid chars after exclusion — fall back to unconstrained.
            filtered = allowed;
        }

        var ch = CharRangeHelpers.SampleFromRanges(filtered, ctx);
        sb.Append(ch);
    }

    private void GenerateLiteral(IGenerationContext ctx, char ch, StringBuilder sb)
    {
        if (ignoreCase && char.IsLetter(ch))
        {
            var flip = ctx.Generate(Conjecture.Strategy.Booleans());
            sb.Append(flip ? (char.IsUpper(ch) ? char.ToLower(ch) : char.ToUpper(ch)) : ch);
        }
        else
        {
            sb.Append(ch);
        }
    }

    private void GenerateQuantifier(
        IGenerationContext ctx,
        Quantifier q,
        StringBuilder sb,
        Dictionary<int, string> captures,
        Dictionary<string, string> namedCaptures,
        LookaroundWay way)
    {
        const int extraSpan = 16;
        var maxCount = q.Max ?? (q.Min + extraSpan);
        var count = ctx.Generate(Conjecture.Strategy.Integers<int>(q.Min, maxCount));
        for (var i = 0; i < count; i++)
        {
            GenerateNode(ctx, q.Inner, sb, captures, namedCaptures, way);
        }
    }
}