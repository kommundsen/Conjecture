// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Conjecture.Internal;

/// <summary>A constant, or a value next to one. The same value always has the same <paramref name="Id"/>.</summary>
/// <param name="Value">What a strategy needs to make the constant.</param>
/// <param name="Id">Tells constants of one type apart.</param>
/// <param name="Depth">How many calls away from the test the constant is.</param>
internal readonly record struct Constant<T>(T Value, ulong Id, int Depth);

/// <summary>
/// The constants that the code under test compares with. A random value almost never equals one, so strategies try them as
/// they are. <see cref="CodeReader"/> finds them.
/// </summary>
internal sealed class CodeConstants
{
    // One in this many values is a constant.
    private const int Rarity = 8;

    // Test runners can unload an assembly, and this doesn't keep it alive.
    private static readonly ConditionalWeakTable<MemberInfo, CodeConstants> Cache = [];

    private readonly ConditionalWeakTable<object, object> pools = [];

    internal Dictionary<long, int> Integers { get; } = [];

    internal Dictionary<double, int> Doubles { get; } = [];

    internal Dictionary<decimal, int> Decimals { get; } = [];

    internal Dictionary<string, int> Strings { get; } = [];

    /// <summary>Dates, with or without a time, in ticks.</summary>
    internal Dictionary<long, int> Moments { get; } = [];

    internal Dictionary<long, int> Durations { get; } = [];

    internal Dictionary<long, int> TimesOfDay { get; } = [];

    /// <summary>What a <see cref="decimal"/> can be compared with. A whole number is in the code as an integer.</summary>
    internal IEnumerable<(decimal Value, int Depth)> DecimalsAndIntegers =>
        Decimals.Select(c => (c.Key, c.Value)).Concat(Integers.Select(c => ((decimal)c.Key, c.Value)));

    internal static ulong IdOf(decimal value)
    {
        // 1.0 and 1.00 are the same number.
        var bits = decimal.GetBits(value / 1.0000000000000000000000000000m);
        return bits.Aggregate(0UL, static (id, part) => ShrinkHelper.Mix(id ^ (uint)part));
    }

    /// <summary>The hash code of a string differs from run to run, and this doesn't.</summary>
    internal static ulong IdOf(string text)
    {
        return text.Aggregate((ulong)text.Length, static (id, character) => ShrinkHelper.Mix(id ^ character));
    }

    /// <summary>The constants in the code that <paramref name="test"/> can reach. The test is a method or a state machine type.</summary>
    internal static CodeConstants For(MemberInfo test)
    {
        return Cache.GetValue(test, static test => CodeReader.Read(test));
    }

    /// <summary>The constants of both. One that is in both keeps the place that is nearest to its test.</summary>
    internal static CodeConstants Combine(CodeConstants first, CodeConstants second)
    {
        CodeConstants all = new();
        foreach (var constants in (CodeConstants[])[first, second])
        {
            Add(all.Integers, constants.Integers);
            Add(all.Doubles, constants.Doubles);
            Add(all.Decimals, constants.Decimals);
            Add(all.Strings, constants.Strings);
            Add(all.Moments, constants.Moments);
            Add(all.Durations, constants.Durations);
            Add(all.TimesOfDay, constants.TimesOfDay);
        }

        return all;

        static void Add<T>(Dictionary<T, int> all, Dictionary<T, int> more)
            where T : notnull
        {
            foreach ((var value, var depth) in more)
            {
                all[value] = Math.Min(depth, all.GetValueOrDefault(value, depth));
            }
        }
    }

    /// <summary>
    /// Chooses a constant for some of the values. Always takes one number from <paramref name="random"/>, so that a seed gives
    /// the same other values when the code gets other constants.
    /// </summary>
    /// <param name="random">Where to choose with.</param>
    /// <param name="strategy">The strategy that asks. It must always give the same <paramref name="find"/>.</param>
    /// <param name="find">Finds the constants that the strategy can make.</param>
    /// <param name="chosen">The constant, if there is one.</param>
    internal bool TryChoose<TStrategy, T>(
        IRandom random, TStrategy strategy, Func<TStrategy, CodeConstants, IEnumerable<Constant<T>>> find, [MaybeNullWhen(false)] out T chosen)
        where TStrategy : class
    {
        var choice = random.NextUInt64();
        chosen = default;
        return choice % Rarity == 0 && TryChoose(choice / Rarity, strategy, find, out chosen);
    }

    /// <summary>Chooses a constant every time, if there is one. Always takes one number from <paramref name="random"/>.</summary>
    /// <param name="random">Where to choose with.</param>
    /// <param name="strategy">What asks. It must always give the same <paramref name="find"/>.</param>
    /// <param name="find">Finds the constants that the strategy can make.</param>
    /// <param name="chosen">The constant, if there is one.</param>
    internal bool TryChooseAlways<TStrategy, T>(
        IRandom random, TStrategy strategy, Func<TStrategy, CodeConstants, IEnumerable<Constant<T>>> find, [MaybeNullWhen(false)] out T chosen)
        where TStrategy : class
    {
        return TryChoose(random.NextUInt64(), strategy, find, out chosen);
    }

    private bool TryChoose<TStrategy, T>(
        ulong choice, TStrategy strategy, Func<TStrategy, CodeConstants, IEnumerable<Constant<T>>> find, [MaybeNullWhen(false)] out T chosen)
        where TStrategy : class
    {
        if (!pools.TryGetValue(strategy, out var pool))
        {
            // Tests that run at the same time can share a strategy. They would make the same pool.
            pool = new Pool<T>(find(strategy, this));
            pools.AddOrUpdate(strategy, pool);
        }

        return ((Pool<T>)pool).TryChoose(choice, out chosen);
    }

    private sealed class Pool<T>
    {
        private readonly Constant<T>[][] levels;

        internal Pool(IEnumerable<Constant<T>> constants)
        {
            levels =
            [
                .. constants.GroupBy(c => c.Id).Select(same => same.MinBy(c => c.Depth))
                    .GroupBy(c => c.Depth).OrderBy(level => level.Key).Select(level => level.ToArray()),
            ];
        }

        internal bool TryChoose(ulong choice, [MaybeNullWhen(false)] out T chosen)
        {
            chosen = default;
            if (levels.Length == 0)
            {
                return false;
            }

            // Half of the choices are for the methods nearest to the test, a quarter for the next ones, and so on. So a lot of
            // code further away doesn't crowd out the constants that matter most.
            var level = levels[Math.Min(BitOperations.TrailingZeroCount(choice), levels.Length - 1)];

            // The highest score wins. So when one constant changes, only the choices for that one do.
            var best = level[0];
            var bestScore = Score(best);
            foreach (var constant in level.AsSpan(1))
            {
                var score = Score(constant);
                if (score > bestScore)
                {
                    (best, bestScore) = (constant, score);
                }
            }

            chosen = best.Value;
            return true;

            ulong Score(Constant<T> constant)
            {
                return ShrinkHelper.Mix(choice ^ ShrinkHelper.Mix(constant.Id));
            }
        }
    }
}