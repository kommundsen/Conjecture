// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

internal static class CurrentExample
{
    internal static readonly AsyncLocal<ConjectureData?> Data = new();

    /// <summary>
    /// Lets an <c>[Example]</c> call methods such as <see cref="Property.Maximize"/>. What they record is thrown away, because no
    /// other examples follow from it.
    /// </summary>
    internal static ExplicitScope StartExplicit()
    {
        Data.Value = ConjectureData.ForRecord([]);
        return default;
    }

    internal readonly struct ExplicitScope : IDisposable
    {
        public void Dispose()
        {
            Data.Value = null;
        }
    }
}