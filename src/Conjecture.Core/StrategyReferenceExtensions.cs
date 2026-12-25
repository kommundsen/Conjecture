// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>Methods for strategies of reference types.</summary>
public static class StrategyReferenceExtensions
{
    // Not in StrategyExtensions, because C# can't have both versions of OrNull in one class.
    extension<T>(Strategy<T> source) where T : class
    {
        /// <summary>Also generates <see langword="null"/>, for about 10% of the values.</summary>
        public Strategy<T?> OrNull()
        {
            ArgumentNullException.ThrowIfNull(source);
            return new NullableReferenceStrategy<T>(source);
        }
    }
}
