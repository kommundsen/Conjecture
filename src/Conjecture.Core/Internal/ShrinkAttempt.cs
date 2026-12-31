// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>What became of a candidate: whether it still fails, the nodes that the test used, and the collections and nested values among them.</summary>
internal readonly record struct ShrinkAttempt(Status Status, IReadOnlyList<IRNode> Nodes, IReadOnlyList<CollectionSpan> Collections, NestedValues? Nested = null);