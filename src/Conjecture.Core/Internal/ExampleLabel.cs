// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Whether a label applies to an example, and the lowest share of examples that is enough for it.</summary>
internal readonly record struct ExampleLabel(bool Applies, double AtLeast, double AtMost);