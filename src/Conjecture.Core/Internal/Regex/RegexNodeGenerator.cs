// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;
using System.Text;

namespace Conjecture.Internal;

/// <summary>
/// Shared regex node dispatch logic used by both <see cref="MatchingStrategy"/> and
/// <see cref="ReDoSStringStrategy"/>.  The only behavioural difference — how many
/// repetitions a <see cref="Quantifier"/> produces — is injected as a delegate.
/// </summary>
internal static class RegexNodeGenerator
{
    internal static void GenerateNode(
        IGenerationContext ctx,
        RegexCharacters characters,
        RegexNode node,
        StringBuilder sb,
        Dictionary<int, string> captures,
        Dictionary<string, string> namedCaptures,
        Func<IGenerationContext, Quantifier, int> selectCount)
    {
        switch (node)
        {
            case Literal lit:
                sb.Append(lit.Ch);
                break;

            case CharClass or Dot or UnicodeCategory or WithOptions:
                sb.Append(CharRangeHelpers.SampleFromRanges(characters.For(node), ctx));
                break;

            case Quantifier q:
                {
                    var count = selectCount(ctx, q);
                    for (var i = 0; i < count; i++)
                    {
                        GenerateNode(ctx, characters, q.Inner, sb, captures, namedCaptures, selectCount);
                    }

                    break;
                }

            case Alternation alt:
                {
                    var idx = ctx.Generate(Conjecture.Strategy.Integers<int>(0, alt.Arms.Count - 1));
                    GenerateNode(ctx, characters, alt.Arms[idx], sb, captures, namedCaptures, selectCount);
                    break;
                }

            case Conditional choice:
                {
                    var isYes = Matches(ctx, choice, captures);
                    GenerateNode(ctx, characters, isYes ? choice.Yes : choice.No, sb, captures, namedCaptures, selectCount);
                    break;
                }

            case Sequence seq:
                foreach (var item in seq.Items)
                {
                    GenerateNode(ctx, characters, item, sb, captures, namedCaptures, selectCount);
                }

                break;

            case Group grp:
                {
                    var startPos = sb.Length;
                    GenerateNode(ctx, characters, grp.Inner, sb, captures, namedCaptures, selectCount);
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
                break;

            case Backreference br:
                sb.Append(captures.TryGetValue(br.Index, out var text) ? text : string.Empty);
                break;

            case NamedBackreference nbr:
                sb.Append(namedCaptures.TryGetValue(nbr.Name, out var namedText) ? namedText : string.Empty);
                break;

            case LookaroundAssertion:
                break;

            default:
                throw new NotSupportedException($"Unsupported node type: {node.GetType().Name}");
        }
    }
    /// <summary>Whether to go on with the first part of <paramref name="choice"/>.</summary>
    internal static bool Matches(IGenerationContext ctx, Conditional choice, Dictionary<int, string> captures)
    {
        return choice.CaptureIndex is { } index ? captures.ContainsKey(index) : ctx.Generate(Conjecture.Strategy.Booleans());
    }
}