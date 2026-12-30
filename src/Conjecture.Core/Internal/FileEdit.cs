// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>A part of a file that was replaced.</summary>
/// <param name="At">Where it is.</param>
/// <param name="Removed">How many bytes are gone from there.</param>
/// <param name="Added">How many bytes came instead.</param>
internal readonly record struct FileEdit(int At, int Removed, int Added)
{
    /// <summary>Where the byte at <paramref name="position"/> is after the change, or <see langword="null"/> if it is gone.</summary>
    internal int? Move(int position)
    {
        return position < At ? position
            : position >= At + Removed ? position + Added - Removed
            : position == At && Added > 0 ? position
            : null;
    }
}
