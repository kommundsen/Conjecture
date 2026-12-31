// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

internal sealed class RecursiveStrategy<T> : Strategy<T>
{
    private readonly Strategy<T>[] levels;

    internal RecursiveStrategy(Strategy<T> baseCase, Func<Strategy<T>, Strategy<T>> recursive, int maxDepth)
    {
        if (maxDepth < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDepth), "maxDepth must be >= 0.");
        }

        this.levels = new Strategy<T>[maxDepth + 1];
        this.levels[0] = new Level(baseCase, 0);
        for (var i = 1; i <= maxDepth; i++)
        {
            this.levels[i] = new Level(recursive(this.levels[i - 1]), i);
        }
    }

    internal override T Generate(ConjectureData data)
    {
        var depth = (int)data.NextInteger(0, (ulong)(this.levels.Length - 1));
        return this.levels[depth].Generate(data);
    }

    /// <summary>Notes where the values are, so that shrinking can replace one with another inside it.</summary>
    private sealed class Level(Strategy<T> strategy, int depth) : Strategy<T>
    {
        internal override T Generate(ConjectureData data)
        {
            var start = data.StartValue();
            if (depth == 0)
            {
                data.NoteEnd();
            }

            var value = strategy.Generate(data);
            data.EndValue(start, typeof(RecursiveStrategy<T>), depth);
            return value;
        }
    }
}