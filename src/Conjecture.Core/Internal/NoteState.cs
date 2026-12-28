// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>What the example in an <see cref="ExampleNote"/> was doing.</summary>
internal enum NoteState
{
    Ended,
    MakingValues,
    Running,
}