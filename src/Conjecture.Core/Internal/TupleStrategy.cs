// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;

namespace Conjecture.Internal;

/// <summary>Generates a <see cref="ValueTuple"/> of any size. One with eight or more elements has another tuple as its last part.</summary>
internal sealed class TupleStrategy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>(
    IGeneratableStrategy[] parts) : Strategy<T>
{
    internal override T Generate(ConjectureData data)
    {
        return data.Experiment is null ? Draw(data) : data.DrawObject(() => Draw(data));
    }

    private T Draw(ConjectureData data)
    {
        var values = new object?[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            values[i] = data.Experiment is { } experiment ? experiment.DrawPart(data, parts[i].GenerateBoxed) : parts[i].GenerateBoxed(data);
        }

        return (T)Activator.CreateInstance(typeof(T), values)!;
    }
}