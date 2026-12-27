// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

internal static class CurrentExample
{
    internal static readonly AsyncLocal<ConjectureData?> Data = new();

    /// <summary>
    /// Lets a <c>[Sample]</c> call methods such as <see cref="Property.Maximize"/>. What they record is thrown away, because no
    /// other examples follow from a sample.
    /// </summary>
    internal static SampleScope StartSample()
    {
        Data.Value = ConjectureData.ForRecord([]);
        return default;
    }

    internal readonly struct SampleScope : IDisposable
    {
        public void Dispose()
        {
            Data.Value = null;
        }
    }
}
