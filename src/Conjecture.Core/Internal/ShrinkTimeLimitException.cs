// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Leaves a shrink pass when the time for shrinking is up, or something else ends the search. <see cref="Shrinker"/> catches it.</summary>
internal sealed class ShrinkTimeLimitException : Exception;