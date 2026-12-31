// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;
using System.Runtime.CompilerServices;

using Conjecture.Internal;

namespace Conjecture;

public static partial class Property
{
    /// <summary>
    /// Checks that two implementations give the same answers, such as old and new code after refactoring, or a fast method and a
    /// simple one. An exception is an answer too, and only its type counts.
    /// </summary>
    /// <remarks>
    /// Without a <paramref name="comparer"/>, collections are equal when their elements are. An <c>Equals</c> that someone wrote decides
    /// for its type. Other records and structs compare their fields, and other classes their public properties and fields.
    /// </remarks>
    /// <typeparam name="T">The type of the input.</typeparam>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="strategy">Strategy for the input. Both implementations get an equal input of their own, so they may change it.</param>
    /// <param name="expected">The implementation that is right, such as the old code.</param>
    /// <param name="actual">The implementation to check, such as the new code.</param>
    /// <param name="comparer">Decides whether two results are equal, for example when small differences don't matter.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="actual"/> or <paramref name="expected"/> applies, or else the defaults. A lambda is in the assembly of the test,
    /// and a method that is passed by its name is where it was written.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when the answers differ.</exception>
    /// <exception cref="ConjectureException">Thrown when both implementations throw for every input, so no result was compared.</exception>
    /// <example>
    /// <code>
    /// await Property.ForAllEqual(Strategy.Strings(), title => OldSlug.From(title), title => NewSlug.From(title));
    /// </code>
    /// </example>
    public static Task ForAllEqual<T, TResult>(
        Strategy<T> strategy,
        Func<T, TResult> expected,
        Func<T, TResult> actual,
        IEqualityComparer<TResult>? comparer = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        return RunEqual(
            strategy, input => expected(input), input => actual(input), comparer, SettingsFor(expected, actual, settings), cancellationToken);
    }

    /// <summary>
    /// Checks that two asynchronous implementations give the same answers, such as old and new code after refactoring. Works like
    /// the overload without tasks.
    /// </summary>
    /// <remarks>
    /// Without a <paramref name="comparer"/>, collections are equal when their elements are. An <c>Equals</c> that someone wrote decides
    /// for its type. Other records and structs compare their fields, and other classes their public properties and fields.
    /// </remarks>
    /// <typeparam name="T">The type of the input.</typeparam>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="strategy">Strategy for the input. Both implementations get an equal input of their own, so they may change it.</param>
    /// <param name="expected">The implementation that is right, such as the old code.</param>
    /// <param name="actual">The implementation to check, such as the new code.</param>
    /// <param name="comparer">Decides whether two results are equal, for example when small differences don't matter.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="actual"/> or <paramref name="expected"/> applies, or else the defaults. A lambda is in the assembly of the test,
    /// and a method that is passed by its name is where it was written.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when the answers differ.</exception>
    /// <exception cref="ConjectureException">Thrown when both implementations throw for every input, so no result was compared.</exception>
    [OverloadResolutionPriority(TaskPriority)]
    public static Task ForAllEqual<T, TResult>(
        Strategy<T> strategy,
        Func<T, Task<TResult>> expected,
        Func<T, Task<TResult>> actual,
        IEqualityComparer<TResult>? comparer = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        return RunEqual(
            strategy, input => expected(input), input => actual(input), comparer, SettingsFor(expected, actual, settings), cancellationToken);
    }

    /// <summary>
    /// Checks that two asynchronous implementations give the same answers, such as old and new code after refactoring. Works like
    /// the overload without tasks.
    /// </summary>
    /// <remarks>
    /// Without a <paramref name="comparer"/>, collections are equal when their elements are. An <c>Equals</c> that someone wrote decides
    /// for its type. Other records and structs compare their fields, and other classes their public properties and fields.
    /// </remarks>
    /// <typeparam name="T">The type of the input.</typeparam>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="strategy">Strategy for the input. Both implementations get an equal input of their own, so they may change it.</param>
    /// <param name="expected">The implementation that is right, such as the old code.</param>
    /// <param name="actual">The implementation to check, such as the new code.</param>
    /// <param name="comparer">Decides whether two results are equal, for example when small differences don't matter.</param>
    /// <param name="settings">
    /// Settings for this run. When <see langword="null"/>, <c>[assembly: ConjectureSettings]</c> of the assembly that has
    /// <paramref name="actual"/> or <paramref name="expected"/> applies, or else the defaults. A lambda is in the assembly of the test,
    /// and a method that is passed by its name is where it was written.
    /// </param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <exception cref="PropertyFailedException">Thrown when the answers differ.</exception>
    /// <exception cref="ConjectureException">Thrown when both implementations throw for every input, so no result was compared.</exception>
    [OverloadResolutionPriority(ValueTaskPriority)]
    public static Task ForAllEqual<T, TResult>(
        Strategy<T> strategy,
        Func<T, ValueTask<TResult>> expected,
        Func<T, ValueTask<TResult>> actual,
        IEqualityComparer<TResult>? comparer = null,
        ConjectureSettings? settings = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        return RunEqual(
            strategy, input => expected(input), input => actual(input), comparer, SettingsFor(expected, actual, settings), cancellationToken);
    }

    private static ConjectureSettings SettingsFor(Delegate expected, Delegate actual, ConjectureSettings? settings)
    {
        MethodInfo[] methods = [actual.Method, expected.Method];
        settings = SettingsResolver.Resolve(settings, methods.Select(static method => method.Module.Assembly));

        // A method of .NET can be the right implementation, but its code has nothing to do with the project.
        var tests = methods.Where(static method => method.DeclaringType is not { } type || !ValueDisplay.IsFrameworkType(type)).ToList();
        return settings with { Test = tests.ElementAtOrDefault(0), OtherTest = tests.ElementAtOrDefault(1) };
    }

    private static async Task RunEqual<T, TResult>(
        Strategy<T> strategy,
        Func<T, object?> expected,
        Func<T, object?> actual,
        IEqualityComparer<TResult>? comparer,
        ConjectureSettings settings,
        CancellationToken cancellationToken)
    {
        ImplementationComparer<T> implementations = new(
            expected, actual, comparer is null ? null : (left, right) => comparer.Equals((TResult?)left, (TResult?)right));
        var result = await RunValues(
            strategy,
            (data, value) => implementations.Compare(value, strategy.Generate(ConjectureData.ForRecord(data.IRNodes))),
            settings,
            keepsFailure: false,
            cancellationToken);
        if (!result.Passed)
        {
            var message = CounterexampleFormatter.FormatAll(result, failure => failure.Failure is AnswersDifferException different
                ? $"{FormatFailure(failure, strategy)}{Environment.NewLine}{different.Message}"
                : FormatFailure(failure, strategy));
            throw new PropertyFailedException(message, AnswersDifferException.FindThrown(result.Failure!));
        }

        if (implementations.OnlyException is { } exception)
        {
            throw new ConjectureException(
                "Both implementations threw an exception for every input, so no result was compared. Use a strategy that also makes valid input. "
                + $"The last exception was {exception.GetType().FullName}: {exception.Message}");
        }
    }
}