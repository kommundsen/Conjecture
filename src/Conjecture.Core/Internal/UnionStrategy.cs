// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

namespace Conjecture.Internal;

/// <summary>One case type of a C# union.</summary>
/// <param name="Constructor">Makes the union from a value of the case type.</param>
/// <param name="Strategy">Generates that value.</param>
/// <param name="IsRecursive">Whether the case type can contain the union itself.</param>
internal sealed record UnionCase(ConstructorInfo Constructor, IGeneratableStrategy Strategy, bool IsRecursive);

/// <summary>Generates a C# union. Shrinks toward the first case.</summary>
internal sealed class UnionStrategy<T>(UnionCase[] cases) : Strategy<T>
{
    private const int MaxDepth = 5;

    [ThreadStatic]
    private static int depth;

    private readonly UnionCase[] lastCases = [.. cases.Where(c => !c.IsRecursive)];

    internal override T Generate(ConjectureData data)
    {
        var start = data.StartValue();
        var choices = depth < MaxDepth ? cases : lastCases;
        var choice = choices[(int)data.NextInteger(0, (ulong)(choices.Length - 1))];

        depth++;
        try
        {
            var value = choice.Strategy.GenerateBoxed(data);
            var union = (T)choice.Constructor.Invoke(BindingFlags.DoNotWrapExceptions, null, [value], null);
            data.EndValue(start, typeof(UnionStrategy<T>));
            return union;
        }
        finally
        {
            depth--;
        }
    }
}