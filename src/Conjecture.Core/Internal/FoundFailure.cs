// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>An example that failed in another way than the ones before it.</summary>
/// <param name="Nodes">The example.</param>
/// <param name="Failure">What it threw.</param>
/// <param name="ExampleCount">How many examples had run by then.</param>
internal sealed record FoundFailure(IReadOnlyList<IRNode> Nodes, Exception Failure, long ExampleCount);