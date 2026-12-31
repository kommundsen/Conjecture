// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;

using Conjecture.Internal;

namespace Conjecture;

public static partial class Property
{
    /// <summary>
    /// Checks that a type follows the rules of the .NET interfaces that it implements, which the compiler can't check. Equal values need equal
    /// hash codes, for example, and <c>TryParse</c> must not throw.
    /// </summary>
    /// <remarks>
    /// Knows <see cref="IEquatable{T}"/>, <see cref="IComparable{T}"/>, <see cref="IParsable{TSelf}"/>, <see cref="ISpanParsable{TSelf}"/>,
    /// <see cref="IUtf8SpanParsable{TSelf}"/>, <see cref="ISpanFormattable"/> and <see cref="IUtf8SpanFormattable"/>, and the operators that
    /// belong to them. A type that only overrides <see cref="object.Equals(object)"/> is checked too. Texts are written and read with the
    /// invariant culture. A value that contains NaN isn't compared.
    /// </remarks>
    /// <typeparam name="T">The type to check.</typeparam>
    /// <param name="strategy">Strategy for one value. Conjecture also makes values that are equal, or that only differ in the case of letters.</param>
    /// <param name="except">The rules that the type breaks on purpose.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <typeparamref name="T"/> applies, or else the defaults.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when a value breaks a rule.</exception>
    /// <exception cref="ArgumentException">Thrown when <typeparamref name="T"/> has none of the interfaces, so there is nothing to check.</exception>
    /// <example>
    /// <code>
    /// await Property.ForAllInterfaceRules(Strategy.For&lt;OrderId&gt;());
    /// </code>
    /// </example>
    [RequiresUnreferencedCode("Looks for the interfaces and operators of a type, which may be trimmed.")]
    [RequiresDynamicCode("Uses MakeGenericMethod to call the static members of interfaces.")]
    public static Task ForAllInterfaceRules<T>(
        Strategy<T> strategy,
        InterfaceRules except = InterfaceRules.None,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(strategy);
        var rules = InterfaceRule.FindFor<T>(except);
        settings = SettingsResolver.Resolve(settings, typeof(T).Assembly) with { Test = ValueDisplay.IsFrameworkType(typeof(T)) ? null : typeof(T) };
        return RunInterfaceRules(new InterfaceRuleRunner<T>(strategy, rules, InterfaceRule.ReadsText<T>()), settings, cancellationToken);
    }

    /// <summary>Async to report every failure through the task, as the other methods do.</summary>
    private static async Task RunInterfaceRules<T>(InterfaceRuleRunner<T> runner, ConjectureSettings settings, CancellationToken cancellationToken)
        where T : notnull
    {
        // The values are made from each other, so changing one of them alone explains nothing.
        var result = await RunExamples(
            runner.Run,
            settings with { ExplainFailures = false },
            (nodes, seed) => CounterexampleFormatter.FormatExample(runner.Replay(nodes, valueCount: 3), seed, hasAttribute: false),
            keepsFailure: false,
            cancellationToken);
        if (!result.Passed)
        {
            throw new PropertyFailedException(
                CounterexampleFormatter.FormatAll(result, runner.FormatFailure), AnswersDifferException.FindThrown(result.Failure!));
        }
    }
}