// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;

using Conjecture.Generated;

namespace Conjecture;

/// <summary>Static methods for creating and composing Conjecture strategies.</summary>
public static partial class Strategy
{
    /// <summary>Creates a strategy from an imperative body using <see cref="IGenerationContext"/>.</summary>
    public static Strategy<T> Compose<T>(Func<IGenerationContext, T> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return new ComposeStrategy<T>(body);
    }

    /// <summary>Returns a strategy that generates random <see cref="bool"/> values.</summary>
    public static Strategy<bool> Booleans()
    {
        return new BooleanStrategy();
    }

    /// <summary>Returns a strategy that generates random <typeparamref name="T"/> values across the full range of the type.</summary>
    public static Strategy<T> Integers<T>() where T : IBinaryInteger<T>, IMinMaxValue<T>
    {
        return new IntegerStrategy<T>(T.MinValue, T.MaxValue);
    }

    /// <summary>Returns a strategy that generates random <typeparamref name="T"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<T> Integers<T>(T min, T max) where T : IBinaryInteger<T>
    {
        ThrowIfWrongOrder(min, max);
        return new IntegerStrategy<T>(min, max);
    }

    /// <summary>Returns a strategy that generates random <see cref="BigInteger"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<BigInteger> Integers(BigInteger min, BigInteger max)
    {
        return new BigIntegerStrategy(min, max);
    }

    /// <summary>Returns a strategy that generates <typeparamref name="T"/> arrays with length in [<paramref name="minSize"/>, <paramref name="maxSize"/>] and elements drawn from <paramref name="elements"/>.</summary>
    public static Strategy<T[]> Arrays<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ThrowIfInvalidSize(minSize, maxSize);
        return new ArrayStrategy<T>(elements, minSize, maxSize);
    }

    /// <summary>Returns a strategy that always produces <paramref name="value"/>.</summary>
    public static Strategy<T> Constant<T>(T value)
    {
        return new ConstantStrategy<T>(value);
    }

    /// <summary>Returns a strategy that picks uniformly among <paramref name="strategies"/>.</summary>
    public static Strategy<T> OneOf<T>(params Strategy<T>[] strategies)
    {
        ArgumentNullException.ThrowIfNull(strategies);
        return new OneOfStrategy<T>(strategies);
    }

    /// <summary>Returns a strategy that picks uniformly among <paramref name="strategies"/>. Stack-allocated call sites avoid heap-array allocation.</summary>
    public static Strategy<T> OneOf<T>(params ReadOnlySpan<Strategy<T>> strategies)
    {
        if (strategies.IsEmpty)
        {
            throw new ArgumentException("At least one strategy is required.", nameof(strategies));
        }

        var copy = strategies.ToArray();
        return new OneOfStrategy<T>(copy);
    }

    /// <summary>
    /// Returns a strategy that picks a strategy with a weight of 9 nine times as often as one with a weight of 1.
    /// A failing example shrinks to the first one that also fails, so put the simplest one first.
    /// </summary>
    /// <example><code>Strategy.OneOf((9, validOrders), (1, cancelledOrders))</code></example>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a weight is less than 1.</exception>
    [OverloadResolutionPriority(-1)] // OneOf<int>() without arguments fits every overload.
    public static Strategy<T> OneOf<T>(params ReadOnlySpan<(int Weight, Strategy<T> Strategy)> choices)
    {
        if (choices.IsEmpty)
        {
            throw new ArgumentException("At least one strategy is required.", nameof(choices));
        }

        foreach (var (weight, strategy) in choices)
        {
            if (weight < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(choices), weight, "A weight must be 1 or more.");
            }

            ArgumentNullException.ThrowIfNull(strategy, nameof(choices));
        }

        return new WeightedStrategy<T>(choices);
    }

    /// <summary>Returns a strategy that picks uniformly from <paramref name="values"/>.</summary>
    public static Strategy<T> ElementOf<T>(IReadOnlyList<T> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return new ElementOfStrategy<T>(values);
    }

    /// <summary>
    /// Returns a strategy that generates all of <paramref name="values"/> in a random order.
    /// A failing example shrinks toward the order of <paramref name="values"/>.
    /// </summary>
    /// <example><code>from sent in messages from received in Strategy.Permutations(sent) select (sent, received)</code></example>
    public static Strategy<T[]> Permutations<T>(IReadOnlyList<T> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return new PermutationStrategy<T>([.. values]);
    }

    /// <summary>
    /// Returns a strategy that generates some of <paramref name="values"/>, each at most once and in the same order as there.
    /// A value that is in the list twice counts as two values.
    /// </summary>
    /// <param name="values">What to choose from.</param>
    /// <param name="minSize">Smallest number of values.</param>
    /// <param name="maxSize">Largest number of values. <see langword="null"/> means all of them.</param>
    public static Strategy<T[]> Subsets<T>(IReadOnlyList<T> values, int minSize = 0, int? maxSize = null)
    {
        ArgumentNullException.ThrowIfNull(values);
        var largest = maxSize ?? values.Count;
        ArgumentOutOfRangeException.ThrowIfNegative(minSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minSize, values.Count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(largest, values.Count, nameof(maxSize));
        ThrowIfWrongOrder(minSize, largest, nameof(minSize), nameof(maxSize));
        return new SubsetStrategy<T>([.. values], minSize, largest);
    }

    /// <summary>
    /// Returns a strategy that damages <paramref name="validFile"/>: some bytes get another value, are missing or come twice, or the file ends
    /// too early. The result is never the same as <paramref name="validFile"/>, which isn't changed itself.
    /// Three in four damaged JSON files are still valid JSON, and have for example a property that is missing or has another type.
    /// </summary>
    /// <param name="validFile">A small file that the code under test can read. The smaller it is, the more changes hit something that matters.</param>
    public static Strategy<byte[]> DamagedFiles(byte[] validFile)
    {
        ArgumentNullException.ThrowIfNull(validFile);
        ArgumentOutOfRangeException.ThrowIfZero(validFile.Length, nameof(validFile));
        return DamagedFiles(Constant(validFile));
    }

    /// <summary>
    /// Returns a strategy that damages the files from <paramref name="validFiles"/>: some bytes get another value, are missing or come twice,
    /// or the file ends too early. The result is never the same as the valid file.
    /// Three in four damaged JSON files are still valid JSON, and have for example a property that is missing or has another type.
    /// </summary>
    /// <param name="validFiles">Files that the code under test can read, such as from <see cref="ElementOf"/> or what it wrote itself.</param>
    /// <param name="maxChanges">Largest number of changes in one file.</param>
    public static Strategy<byte[]> DamagedFiles(Strategy<byte[]> validFiles, int maxChanges = 3)
    {
        ArgumentNullException.ThrowIfNull(validFiles);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChanges, 1);
        return new DamagedFileStrategy(validFiles, maxChanges);
    }

    /// <summary>Returns a strategy that generates random <typeparamref name="T"/> enum values.</summary>
    public static Strategy<T> Enums<T>() where T : struct, Enum
    {
        return ElementOf(Enum.GetValues<T>());
    }

    /// <summary>Returns a strategy that generates every <see cref="MidpointRounding"/> mode.</summary>
    public static Strategy<MidpointRounding> RoundingModes()
    {
        return Enums<MidpointRounding>();
    }

    /// <summary>Returns a strategy that generates random <see cref="double"/> values across the full range.</summary>
    public static Strategy<double> Doubles()
    {
        return new FloatingPointStrategy<double>();
    }

    /// <summary>Returns a strategy that generates random <see cref="double"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<double> Doubles(double min, double max)
    {
        return new FloatingPointStrategy<double>(min, max);
    }

    /// <summary>Returns a strategy that generates random <see cref="float"/> values across the full range.</summary>
    public static Strategy<float> Floats()
    {
        return new FloatingPointStrategy<float>();
    }

    /// <summary>Returns a strategy that generates random <see cref="float"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<float> Floats(float min, float max)
    {
        return new FloatingPointStrategy<float>(min, max);
    }

    /// <summary>Returns a strategy that generates random <see cref="Half"/> values across the full range.</summary>
    public static Strategy<Half> Halves()
    {
        return new FloatingPointStrategy<Half>();
    }

    /// <summary>Returns a strategy that generates random <see cref="Half"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<Half> Halves(Half min, Half max)
    {
        return new FloatingPointStrategy<Half>(min, max);
    }

    /// <summary>
    /// Returns a strategy that generates random strings. The lengths limit <see cref="string.Length"/>, so a character above U+FFFF,
    /// such as an emoji, counts twice. Surrogates in the range are skipped, so the strings are always valid.
    /// By default they have printable ASCII, and half of them also some letters of other languages, emoji, line breaks
    /// and tabs. For other characters, use <see cref="StringCharacters"/>. With one of the code points, the other one is the end of printable ASCII, 32 or 126,
    /// or the end of Unicode when the given one is past that.
    /// </summary>
    public static Strategy<string> Strings(int minLength = 0, int maxLength = 20, int? minCodePoint = null, int? maxCodePoint = null)
    {
        ThrowIfInvalidSize(minLength, maxLength);
        if (minCodePoint is null && maxCodePoint is null)
        {
            return new StringStrategy(minLength, maxLength);
        }

        var first = minCodePoint ?? (maxCodePoint < 32 ? 0 : 32);
        var last = maxCodePoint ?? (minCodePoint > 126 ? 0x10FFFF : 126);
        ArgumentOutOfRangeException.ThrowIfNegative(first, nameof(minCodePoint));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(last, 0x10FFFF, nameof(maxCodePoint));
        ThrowIfWrongOrder(first, last, nameof(minCodePoint), nameof(maxCodePoint));
        return new StringStrategy(minLength, maxLength, first, last);
    }

    /// <summary>
    /// Returns a strategy that generates random strings of the characters in <paramref name="alphabet"/>. They shrink toward its first
    /// character. The lengths limit <see cref="string.Length"/>, so a character above U+FFFF counts twice.
    /// </summary>
    /// <example><code>Strategy.Strings("ACGT", minLength: 1)</code></example>
    [SuppressMessage("ApiDesign", "RS0026", Justification = "The first argument tells the overloads apart.")]
    public static Strategy<string> Strings(string alphabet, int minLength = 0, int maxLength = 20)
    {
        ArgumentNullException.ThrowIfNull(alphabet);
        ThrowIfInvalidSize(minLength, maxLength);
        return new StringStrategy(alphabet, minLength, maxLength);
    }

    /// <summary>
    /// Returns a strategy that generates random strings of the given <paramref name="characters"/>. The lengths limit
    /// <see cref="string.Length"/>, so a character above U+FFFF, such as an emoji, counts twice.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="characters"/> isn't a member of the enum, or a length is wrong.</exception>
    /// <example><code>Strategy.Strings(StringCharacters.WithControl, minLength: 1)</code></example>
    [SuppressMessage("ApiDesign", "RS0026", Justification = "The first argument tells the overloads apart.")]
    public static Strategy<string> Strings(StringCharacters characters, int minLength = 0, int maxLength = 20)
    {
        ThrowIfInvalidSize(minLength, maxLength);
        return characters switch
        {
            StringCharacters.Text => new StringStrategy(minLength, maxLength),
            StringCharacters.Printable => new StringStrategy(minLength, maxLength, controlCharacters: ""),
            StringCharacters.PrintableAscii => new StringStrategy(minLength, maxLength, 32, 126),
            StringCharacters.WithControl => new StringStrategy(minLength, maxLength, StringStrategy.ControlCharacters),
            _ => throw new ArgumentOutOfRangeException(nameof(characters), characters, "There are no such characters."),
        };
    }

    /// <summary>Returns a strategy that produces <see cref="ValueTuple{T1,T2}"/> tuples from two component strategies.</summary>
    public static Strategy<(T1, T2)> Tuples<T1, T2>(Strategy<T1> first, Strategy<T2> second)
    {
        return first.Zip(second);
    }

    /// <summary>Returns a strategy that produces 3-element tuples from three component strategies.</summary>
    public static Strategy<(T1, T2, T3)> Tuples<T1, T2, T3>(Strategy<T1> first, Strategy<T2> second, Strategy<T3> third)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        return new Internal.TupleStrategy<(T1, T2, T3)>([first, second, third]);
    }

    /// <summary>Returns a strategy that produces 4-element tuples from four component strategies.</summary>
    public static Strategy<(T1, T2, T3, T4)> Tuples<T1, T2, T3, T4>(Strategy<T1> first, Strategy<T2> second, Strategy<T3> third, Strategy<T4> fourth)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        ArgumentNullException.ThrowIfNull(fourth);
        return new Internal.TupleStrategy<(T1, T2, T3, T4)>([first, second, third, fourth]);
    }

    /// <summary>Returns a strategy that generates <see cref="List{T}"/> with size in [<paramref name="minSize"/>, <paramref name="maxSize"/>].</summary>
    public static Strategy<List<T>> Lists<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ThrowIfInvalidSize(minSize, maxSize);
        return new ListStrategy<T>(elements, minSize, maxSize);
    }

    /// <summary>Returns a strategy that generates <see cref="HashSet{T}"/> with unique elements and size in [<paramref name="minSize"/>, <paramref name="maxSize"/>].</summary>
    public static Strategy<HashSet<T>> Sets<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ThrowIfInvalidSize(minSize, maxSize);
        return new SetStrategy<T, HashSet<T>>(elements, static size => new(size), minSize, maxSize);
    }

    /// <summary>Returns a strategy that generates <see cref="Dictionary{TKey,TValue}"/> with unique keys and size in [<paramref name="minSize"/>, <paramref name="maxSize"/>].</summary>
    public static Strategy<Dictionary<TKey, TValue>> Dictionaries<TKey, TValue>(Strategy<TKey> keys, Strategy<TValue> values, int minSize = 0, int maxSize = 100)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(values);
        ThrowIfInvalidSize(minSize, maxSize);
        return new DictionaryStrategy<TKey, TValue, Dictionary<TKey, TValue>>(keys, values, static size => new(size), minSize, maxSize);
    }

    /// <summary>Returns a strategy that generates recursive data structures up to <paramref name="maxDepth"/> levels deep.</summary>
    /// <typeparam name="T">The type of value to generate.</typeparam>
    /// <param name="baseCase">Strategy for leaf nodes (depth 0). Used whenever the target depth is exhausted.</param>
    /// <param name="recursive">
    ///   Factory that receives a <c>self</c> strategy (which recurses at depth − 1) and returns a strategy
    ///   for non-leaf nodes. The engine substitutes <paramref name="baseCase"/> for <c>self</c> at depth 0.
    ///   Keep <paramref name="baseCase"/> among its choices. Without it, every branch has the same depth.
    /// </param>
    /// <param name="maxDepth">Maximum recursion depth. Generated values have depth in [0, maxDepth]. Must be ≥ 0.</param>
    /// <returns>
    ///   A <see cref="Strategy{T}"/> whose generated values have depth at most <paramref name="maxDepth"/>.
    ///   The depth node is an IR integer, so the shrinker shrinks it toward 0, producing shallower structures
    ///   when shrinking a counterexample.
    /// </returns>
    /// <example>
    /// <code>
    /// // Expression tree: Literal | Add | Mul, up to 5 levels deep
    /// Strategy&lt;Expr&gt; exprStrategy = Strategy.Recursive&lt;Expr&gt;(
    ///     baseCase: Strategy.Integers&lt;int&gt;(0, 100).Select(n =&gt; (Expr)new Literal(n)),
    ///     recursive: self =&gt; Strategy.OneOf(
    ///         Strategy.Integers&lt;int&gt;(0, 100).Select(n =&gt; (Expr)new Literal(n)),
    ///         Strategy.Tuples(self, self).Select(t =&gt; (Expr)new Add(t.Item1, t.Item2)),
    ///         Strategy.Tuples(self, self).Select(t =&gt; (Expr)new Mul(t.Item1, t.Item2))),
    ///     maxDepth: 5);
    /// </code>
    /// </example>
    public static Strategy<T> Recursive<T>(Strategy<T> baseCase, Func<Strategy<T>, Strategy<T>> recursive, int maxDepth = 5)
    {
        ArgumentNullException.ThrowIfNull(baseCase);
        ArgumentNullException.ThrowIfNull(recursive);
        return new RecursiveStrategy<T>(baseCase, recursive, maxDepth);
    }

    /// <summary>
    /// Returns a strategy that runs up to <paramref name="maxSteps"/> commands on a state machine.
    /// The example fails when <see cref="IStateMachine{TState, TCommand}.Invariant"/> throws, and shrinks to fewer and simpler commands.
    /// </summary>
    /// <param name="machine">The state machine. All examples use it, so keep what changes in <typeparamref name="TState"/> and not in fields.</param>
    /// <param name="maxSteps">Largest number of commands in one run.</param>
    /// <example><code>Strategy.StateMachineRuns(new CounterMachine(), maxSteps: 50)</code></example>
    public static Strategy<StateMachineRun<TState>> StateMachineRuns<TState, TCommand>(IStateMachine<TState, TCommand> machine, int maxSteps = 50)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentOutOfRangeException.ThrowIfNegative(maxSteps);
        return new StateMachineStrategy<TState, TCommand>(machine, maxSteps);
    }

    /// <summary>
    /// Returns a strategy that generates chains of calls, such as LINQ queries or the calls of a fluent API. Each call is made on what the
    /// one before it returned. Run a chain with <see cref="CallChain{TStart, TResult}.Run"/>, for example on two implementations.
    /// </summary>
    /// <typeparam name="TStart">What the first call is made on.</typeparam>
    /// <typeparam name="TResult">What the last call returns. With <see cref="object"/>, a chain can end with any call.</typeparam>
    /// <param name="configure">Adds the calls that a chain can have. The types of their parameters decide which one can follow which.</param>
    /// <param name="minCalls">Smallest number of calls.</param>
    /// <param name="maxCalls">Largest number of calls, up to 1,000.</param>
    /// <exception cref="ArgumentException">Thrown when there is no such chain, or when a call can't be in any.</exception>
    /// <example>
    /// <code>
    /// Strategy&lt;CallChain&lt;IEnumerable&lt;int&gt;, object?&gt;&gt; queries = Strategy.CallChains&lt;IEnumerable&lt;int&gt;, object?&gt;(calls => calls
    ///     .Add((IEnumerable&lt;int&gt; q) => q.Distinct())
    ///     .Add((IEnumerable&lt;int&gt; q, int n) => q.Skip(n), Strategy.Integers(0, 5))
    ///     .Add((IEnumerable&lt;int&gt; q) => q.Count()));
    /// </code>
    /// </example>
    public static Strategy<CallChain<TStart, TResult>> CallChains<TStart, TResult>(
        Action<CallChainConfiguration> configure, int minCalls = 0, int maxCalls = 10)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ThrowIfInvalidSize(minCalls, maxCalls);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxCalls, 1000);
        return new CallChainStrategy<TStart, TResult>(configure, minCalls, maxCalls);
    }

    /// <summary>Returns a strategy that generates random <see cref="DateTimeOffset"/> values across the full range.</summary>
    public static Strategy<DateTimeOffset> DateTimeOffsets()
    {
        return new DateTimeOffsetStrategy(DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
    }

    /// <summary>Returns a strategy that generates random <see cref="DateTimeOffset"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<DateTimeOffset> DateTimeOffsets(DateTimeOffset min, DateTimeOffset max)
    {
        ThrowIfWrongOrder(min, max);
        return new DateTimeOffsetStrategy(min, max);
    }

    /// <summary>Returns a strategy that generates random <see cref="TimeSpan"/> values across the full range.</summary>
    public static Strategy<TimeSpan> TimeSpans()
    {
        return new TimeSpanStrategy(TimeSpan.MinValue, TimeSpan.MaxValue);
    }

    /// <summary>Returns a strategy that generates random <see cref="TimeSpan"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<TimeSpan> TimeSpans(TimeSpan min, TimeSpan max)
    {
        ThrowIfWrongOrder(min, max);
        return new TimeSpanStrategy(min, max);
    }

    /// <summary>Returns a strategy that generates random <see cref="DateOnly"/> values across the full range.</summary>
    public static Strategy<DateOnly> DateOnlys()
    {
        return new DateOnlyStrategy(DateOnly.MinValue, DateOnly.MaxValue);
    }

    /// <summary>Returns a strategy that generates random <see cref="DateOnly"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<DateOnly> DateOnlys(DateOnly min, DateOnly max)
    {
        ThrowIfWrongOrder(min, max);
        return new DateOnlyStrategy(min, max);
    }

    /// <summary>Returns a strategy that generates random <see cref="TimeOnly"/> values across the full range.</summary>
    public static Strategy<TimeOnly> TimeOnlys()
    {
        return new TimeOnlyStrategy(TimeOnly.MinValue, TimeOnly.MaxValue);
    }

    /// <summary>Returns a strategy that generates random <see cref="TimeOnly"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<TimeOnly> TimeOnlys(TimeOnly min, TimeOnly max)
    {
        ThrowIfWrongOrder(min, max);
        return new TimeOnlyStrategy(min, max);
    }

    /// <summary>Returns a strategy that generates identifier strings of the form <c>[a-z]+\d+</c>. The alpha prefix is generated via IR string nodes so <c>StringAwarePass</c> can shrink it toward 'a', and the digit suffix is generated so <c>NumericAwareShrinkPass</c> can shrink it.</summary>
    public static Strategy<string> IdentifierStrings(
        int minPrefixLength = 1,
        int maxPrefixLength = 6,
        int minDigits = 1,
        int maxDigits = 4)
    {
        ThrowIfInvalidSize(minPrefixLength, maxPrefixLength);
        ThrowIfInvalidSize(minDigits, maxDigits);
        return new IdentifierStringStrategy(minPrefixLength, maxPrefixLength, minDigits, maxDigits);
    }

    /// <summary>Returns a strategy that generates strings of the form <c>[prefix][digits][suffix]</c> where the digit part is generated via IR string nodes so <c>NumericAwareShrinkPass</c> can shrink it.</summary>
    public static Strategy<string> NumericStrings(
        int minDigits = 1,
        int maxDigits = 6,
        string? prefix = null,
        string? suffix = null)
    {
        ThrowIfInvalidSize(minDigits, maxDigits);
        return new NumericStringStrategy(minDigits, maxDigits, prefix, suffix);
    }

    /// <summary>Returns a strategy that generates version strings of the form <c>MAJOR.MINOR.PATCH</c> where each component is a numeric string generated via IR string nodes so <c>NumericAwareShrinkPass</c> can shrink each segment independently.</summary>
    public static Strategy<string> VersionStrings(
        int maxMajor = 9,
        int maxMinor = 9,
        int maxPatch = 9)
    {
        ThrowIfNotDigit(maxMajor);
        ThrowIfNotDigit(maxMinor);
        ThrowIfNotDigit(maxPatch);
        return new VersionStringStrategy(maxMajor, maxMinor, maxPatch);
    }

    /// <summary>Returns a strategy that generates DNS-like host names: 1..<paramref name="maxLabels"/> labels of lowercase alphanumerics joined by '.', with a TLD-shaped final label (lowercase letters only, length >= 2).</summary>
    public static Strategy<string> HostNameStrings(int minLabels = 1, int maxLabels = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minLabels, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLabels, minLabels);
        return new HostNameStringStrategy(minLabels, maxLabels);
    }

    /// <summary>Returns a strategy that generates random <see cref="Guid"/> values.</summary>
    public static Strategy<Guid> Guids()
    {
        return new GuidStrategy();
    }

    /// <summary>Returns a strategy that generates <see cref="Version"/> values with components in the configured ranges. Components default to a small range so shrinking converges quickly.</summary>
    public static Strategy<Version> Versions(int maxMajor = 9, int maxMinor = 9, int maxBuild = 9, int maxRevision = 9)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxMajor);
        ArgumentOutOfRangeException.ThrowIfNegative(maxMinor);
        ArgumentOutOfRangeException.ThrowIfNegative(maxBuild);
        ArgumentOutOfRangeException.ThrowIfNegative(maxRevision);
        return new VersionStrategy(maxMajor, maxMinor, maxBuild, maxRevision);
    }

    /// <summary>Returns a strategy that generates random <see cref="decimal"/> values.</summary>
    public static Strategy<decimal> Decimals()
    {
        return new DecimalStrategy();
    }

    /// <summary>Returns a strategy that generates random <see cref="decimal"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<decimal> Decimals(decimal min, decimal max)
    {
        ThrowIfWrongOrder(min, max);
        return new DecimalRangeStrategy(min, max);
    }

    /// <summary>Returns a strategy that generates <see cref="decimal"/> values in [<paramref name="min"/>, <paramref name="max"/>] with at most <paramref name="scale"/> decimal places, such as amounts of money.</summary>
    public static Strategy<decimal> Decimals(decimal min, decimal max, int scale)
    {
        ThrowIfWrongOrder(min, max);
        ArgumentOutOfRangeException.ThrowIfNegative(scale);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(scale, 28);

        decimal factor = new(1, 0, 0, false, (byte)scale);
        if (min < long.MinValue * factor || max > long.MaxValue * factor)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "The range has too many values at this scale. Use a smaller range or scale.");
        }

        var first = Math.Ceiling(min / factor);
        var last = Math.Floor(max / factor);
        return first > last
            ? throw new ArgumentException($"No value between {Internal.ValueDisplay.Format(min)} and {Internal.ValueDisplay.Format(max)} has at most {scale} decimal places.", nameof(scale))
            : Integers((long)first, (long)last).Select(value => value * factor);
    }

    /// <summary>Returns a strategy that generates random <see cref="DateTime"/> values across the full range.</summary>
    public static Strategy<DateTime> DateTimes()
    {
        return new DateTimeStrategy(DateTime.MinValue, DateTime.MaxValue);
    }

    /// <summary>Returns a strategy that generates random <see cref="DateTime"/> values in [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public static Strategy<DateTime> DateTimes(DateTime min, DateTime max)
    {
        ThrowIfWrongOrder(min, max);
        return new DateTimeStrategy(min, max);
    }

    /// <summary>Returns a strategy that generates random <see cref="char"/> values across the full Unicode range.</summary>
    public static Strategy<char> Chars()
    {
        return new CharStrategy();
    }

    /// <summary>Returns a strategy that generates <see cref="System.Net.IPAddress"/> values for the specified address family.</summary>
    /// <param name="kind">Which address families to generate. Must not be zero.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="kind"/> has no flags set.</exception>
    public static Strategy<System.Net.IPAddress> IPAddresses(IPAddressKind kind = IPAddressKind.Both)
    {
        return kind == 0
                ? throw new ArgumentException("At least one IPAddressKind flag must be set.", nameof(kind))
                : new IPAddressStrategy(kind);
    }

    /// <summary>Returns a strategy that generates <see cref="System.Net.IPEndPoint"/> values composed from <paramref name="addresses"/> and <paramref name="ports"/>.</summary>
    /// <param name="addresses">Address strategy; defaults to <c>IPAddresses(IPAddressKind.Both)</c>.</param>
    /// <param name="ports">Port strategy; defaults to <c>Integers&lt;int&gt;(0, 65535)</c>.</param>
    public static Strategy<System.Net.IPEndPoint> IPEndPoints(Strategy<System.Net.IPAddress>? addresses = null, Strategy<int>? ports = null)
    {
        return new IPEndPointStrategy(
                addresses ?? IPAddresses(),
                ports ?? Integers<int>(0, 65535));
    }

    /// <summary>Returns a strategy that generates <see cref="Uri"/> values of the requested <paramref name="kind"/>, optionally restricted to <paramref name="schemes"/>.</summary>
    public static Strategy<Uri> Uris(UriKind kind = UriKind.Absolute, IReadOnlyList<string>? schemes = null)
    {
        var resolvedSchemes = schemes ?? ["http", "https"];
        return resolvedSchemes.Count == 0
            ? throw new ArgumentException("At least one scheme is required.", nameof(schemes))
            : new UriStrategy(kind, resolvedSchemes);
    }

    /// <summary>Returns a strategy that generates <see cref="System.Net.Mail.MailAddress"/> values with locally-generated user and host parts.</summary>
    public static Strategy<System.Net.Mail.MailAddress> EmailAddresses()
    {
        return new MailAddressStrategy();
    }

    /// <summary>Returns a strategy that generates RFC 5321-shaped email address strings.</summary>
    public static Strategy<string> EmailAddressStrings()
    {
        return new EmailAddressStringStrategy();
    }

    /// <summary>Returns a strategy that generates random <see cref="Rune"/> values across the full Unicode scalar range (U+0000..U+10FFFF, excluding surrogates).</summary>
    public static Strategy<Rune> Runes()
    {
        return new RuneStrategy(new Rune(0), new Rune(0x10FFFF));
    }

    /// <summary>Returns a strategy that generates random <see cref="Rune"/> values in [<paramref name="min"/>, <paramref name="max"/>], excluding surrogates.</summary>
    public static Strategy<Rune> Runes(Rune min, Rune max)
    {
        ThrowIfWrongOrder(min, max);
        return new RuneStrategy(min, max);
    }

    /// <summary>
    /// Returns the default strategy for <typeparamref name="T"/>: a built-in type, a type of your own, or a
    /// collection, tuple or union of those. For your own types, the source generator writes the strategy.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the type has no strategy.</exception>
    public static Strategy<T> For<T>()
    {
        return StrategyRegistry.Resolve<T>();
    }

    /// <summary>Returns a strategy for <typeparamref name="T"/> with property overrides applied via <paramref name="configure"/>. It must be a type of your own.</summary>
    /// <remarks>
    /// When it generates a value, it throws a <see cref="ConjectureException"/> if no strategy was generated for the type, or if an
    /// override has no effect, such as one of a calculated property. The test then stops, without a failing example.
    /// </remarks>
    public static Strategy<T> For<T>(Action<ForConfiguration<T>> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ForConfiguration<T> cfg = new();
        configure(cfg);
        return Compose<T>(ctx => ctx.Generate(StrategyRegistry.ResolveWithOverrides(cfg)));
    }

    /// <summary>Returns a strategy that generates <see cref="Index"/> values whose <c>Value</c> falls in <c>[0, maxValue]</c>. Both from-start and from-end forms are produced; shrinks toward <c>(Index)0</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxValue"/> is negative.</exception>
    public static Strategy<Index> Indices(int maxValue = 100)
    {
        return maxValue < 0
                ? throw new ArgumentOutOfRangeException(nameof(maxValue), maxValue, "maxValue must be non-negative.")
                : Tuples(Integers<int>(0, maxValue), Booleans()).Select(static t => new Index(t.Item1, t.Item2));
    }

    /// <summary>Returns a strategy that generates <see cref="Range"/> values whose <c>Start</c> and <c>End</c> indices fall in <c>[0, maxValue]</c>. Mixed from-start/from-end forms are produced. The generated range is well-formed against an array of length <paramref name="maxValue"/>; shrinks toward <c>0..0</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxValue"/> is negative.</exception>
    public static Strategy<Range> Ranges(int maxValue = 100)
    {
        return maxValue < 0
                ? throw new ArgumentOutOfRangeException(nameof(maxValue), maxValue, "maxValue must be non-negative.")
                : Tuples(Integers<int>(0, maxValue), Integers<int>(0, maxValue), Integers<int>(0, 1), Integers<int>(0, 1)).Select(t =>
                {
                    var startPos = t.Item1 <= t.Item2 ? t.Item1 : t.Item2;
                    var endPos = t.Item1 <= t.Item2 ? t.Item2 : t.Item1;
                    var startFromEnd = t.Item3 == 1;
                    var endFromEnd = t.Item4 == 1;
                    var start = startFromEnd ? new Index(maxValue - startPos, true) : new Index(startPos, false);
                    var end = endFromEnd ? new Index(maxValue - endPos, true) : new Index(endPos, false);
                    return new Range(start, end);
                });
    }

    private static readonly ConcurrentDictionary<CultureTypes, CultureInfo[]> CulturesCache = new();

    /// <summary>Returns a strategy that generates random <see cref="CultureInfo"/> values from all cultures, with <see cref="CultureInfo.InvariantCulture"/> at index 0 to guide shrinking.</summary>
    public static Strategy<CultureInfo> Cultures()
    {
        return ElementOf(CulturesCache.GetOrAdd(CultureTypes.AllCultures, static t => BuildCultures(t)));
    }

    /// <summary>Returns a strategy that generates random <see cref="CultureInfo"/> values matching <paramref name="types"/>, with <see cref="CultureInfo.InvariantCulture"/> at index 0 to guide shrinking.</summary>
    public static Strategy<CultureInfo> Cultures(CultureTypes types)
    {
        return ElementOf(CulturesCache.GetOrAdd(types, static t => BuildCultures(t)));
    }

    private static CultureInfo[] BuildCultures(CultureTypes types)
    {
        List<CultureInfo> result = [CultureInfo.InvariantCulture];
        foreach (var culture in CultureInfo.GetCultures(types))
        {
            if (culture.Name != CultureInfo.InvariantCulture.Name)
            {
                result.Add(culture);
            }
        }

        return [.. result];
    }

    private static void ThrowIfWrongOrder<T>(T min, T max, [CallerArgumentExpression(nameof(min))] string minName = "", [CallerArgumentExpression(nameof(max))] string maxName = "")
        where T : IComparable<T>
    {
        if (min.CompareTo(max) > 0)
        {
            throw new ArgumentOutOfRangeException(minName, $"{minName} ({Internal.ValueDisplay.Format(min)}) must be less than or equal to {maxName} ({Internal.ValueDisplay.Format(max)}).");
        }
    }

    private static void ThrowIfInvalidSize(int min, int max, [CallerArgumentExpression(nameof(min))] string minName = "", [CallerArgumentExpression(nameof(max))] string maxName = "")
    {
        ArgumentOutOfRangeException.ThrowIfNegative(min, minName);
        ThrowIfWrongOrder(min, max, minName, maxName);
    }

    private static void ThrowIfNotDigit(int value, [CallerArgumentExpression(nameof(value))] string name = "")
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value, name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 9, name);
    }
}