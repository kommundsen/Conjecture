// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

namespace Conjecture;

/// <summary>Methods that leave out some of the values of a strategy.</summary>
/// <remarks>They try again when a value doesn't fit. Limits, such as <c>Strategy.Integers(1, 100)</c>, are faster.</remarks>
public static class StrategyFilterExtensions
{
    extension<T>(Strategy<T> source) where T : INumber<T>
    {
        /// <summary>Only generates values above zero.</summary>
        public Strategy<T> Positive()
        {
            return source.Where(static value => value > T.Zero);
        }

        /// <summary>Only generates values below zero.</summary>
        public Strategy<T> Negative()
        {
            return source.Where(static value => value < T.Zero);
        }

        /// <summary>Generates any value except zero.</summary>
        public Strategy<T> NonZero()
        {
            return source.Where(static value => value != T.Zero);
        }
    }

    extension(Strategy<string> source)
    {
        /// <summary>Only generates strings that aren't empty.</summary>
        public Strategy<string> NonEmpty()
        {
            return source.Where(static value => value.Length > 0);
        }
    }

    extension<T>(Strategy<T[]> source)
    {
        /// <summary>Only generates arrays that aren't empty.</summary>
        public Strategy<T[]> NonEmpty()
        {
            return source.Where(static value => value.Length > 0);
        }
    }

    extension<T>(Strategy<List<T>> source)
    {
        /// <summary>Only generates lists that aren't empty.</summary>
        public Strategy<List<T>> NonEmpty()
        {
            return source.Where(static value => value.Count > 0);
        }
    }

    extension<T>(Strategy<IReadOnlySet<T>> source)
    {
        /// <summary>Only generates sets that aren't empty.</summary>
        public Strategy<IReadOnlySet<T>> NonEmpty()
        {
            return source.Where(static value => value.Count > 0);
        }
    }

    extension<TKey, TValue>(Strategy<IReadOnlyDictionary<TKey, TValue>> source)
    {
        /// <summary>Only generates dictionaries that aren't empty.</summary>
        public Strategy<IReadOnlyDictionary<TKey, TValue>> NonEmpty()
        {
            return source.Where(static value => value.Count > 0);
        }
    }

    extension<T>(Strategy<T> _)
    {
        /// <summary>Combines two strategies into a single strategy that generates from either, chosen uniformly at random.</summary>
        public static Strategy<T> operator |(Strategy<T> left, Strategy<T> right)
            => Strategy.OneOf(left, right);
    }
}
