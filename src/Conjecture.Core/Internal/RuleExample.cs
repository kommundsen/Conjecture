// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>What the rules of one example look at.</summary>
/// <param name="A">Any value.</param>
/// <param name="B">Equal to <paramref name="A"/>, the same with its letters in the other case, or any value.</param>
/// <param name="C">Like <paramref name="B"/>.</param>
/// <param name="Text">A text to parse: the one that <paramref name="A"/> writes, a damaged one, or any text.</param>
internal sealed record RuleExample<T>(T A, T B, T C, string Text);
