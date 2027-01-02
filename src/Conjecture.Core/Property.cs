// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Runs properties without a test attribute, for example in a script or inside another test.</summary>
[SuppressMessage("ApiDesign", "RS0026", Justification = "The overloads differ in the type of the second argument.")]
public static partial class Property
{
    /// <summary>Rejects the current example if <paramref name="condition"/> is <see langword="false"/>. Another example is tried instead.</summary>
    /// <param name="condition">What must be true for the example to make sense.</param>
    public static void Assume(bool condition)
    {
        if (!condition)
        {
            throw new UnsatisfiedAssumptionException();
        }
    }

    /// <summary>
    /// Records a number that later examples try to make larger. Only works inside a property test. For an <c>[Example]</c>, it does nothing.
    /// </summary>
    /// <param name="observation">The value to maximize. Must be finite (not NaN or Infinity).</param>
    /// <param name="label">Tells several observations in one test apart. Each label is maximized on its own.</param>
    public static void Maximize(double observation, string label = "default")
    {
        var data = CurrentExample.Data.Value
            ?? throw new InvalidOperationException("Property.Maximize and Property.Minimize only work inside a property test.");
        data.RecordObservation(label, observation);
    }

    /// <summary>
    /// Records a number that later examples try to make smaller. Only works inside a property test. For an <c>[Example]</c>, it does nothing.
    /// </summary>
    /// <param name="observation">The value to minimize. Must be finite (not NaN or Infinity).</param>
    /// <param name="label">Tells several observations in one test apart. Each label is minimized on its own.</param>
    public static void Minimize(double observation, string label = "default")
    {
        Maximize(-observation, label);
    }

    /// <inheritdoc cref="Label(string, bool, double, double)"/>
    public static void Label(string label, bool condition, double atLeast)
    {
        Label(label, condition, atLeast, atMost: 1);
    }

    /// <summary>
    /// Counts the examples that <paramref name="condition"/> is <see langword="true"/> for. The test output shows their share.
    /// <paramref name="atLeast"/> makes the test fail when they are too rare, and <paramref name="atMost"/> when they are too common.
    /// </summary>
    /// <remarks>
    /// Call it in every example, before anything that returns early. An example that doesn't get here counts as one without the
    /// label. An example that is skipped because of <see cref="KnownBug(string, bool)"/> counts too, if it got here. Outside of a
    /// property test, and for an <c>[Example]</c>, it does nothing.
    /// </remarks>
    /// <param name="label">What to call these examples.</param>
    /// <param name="condition">Whether the current example is one of them.</param>
    /// <param name="atLeast">
    /// The lowest share that is enough, such as 0.1 for 10%. When the share is lower, more examples run until it is clear that
    /// this isn't chance.
    /// </param>
    /// <param name="atMost">
    /// The highest share that is allowed, such as 0.02 for 2%, or 0 for none. When the share is higher, more examples run in the
    /// same way.
    /// </param>
    /// <example>
    /// <code>
    /// [PropertyTest]
    /// public void Search_finds_every_item(List&lt;int&gt; items, int x)
    /// {
    ///     Property.Label("x is in the list", items.Contains(x), atLeast: 0.1);
    ///     Property.Label("the list is empty", items.Count == 0, atMost: 0.3);
    ///     Assert.Equal(items.Contains(x), Search(items, x));
    /// }
    /// </code>
    /// </example>
    public static void Label(string label, bool condition, double atLeast = 0, double atMost = 1)
    {
        ArgumentException.ThrowIfNullOrEmpty(label);
        if (double.IsNaN(atLeast) || atLeast < 0 || atLeast > 1)
        {
            throw WrongLimit(label, new(nameof(atLeast), atLeast, "Must be from 0 to 1, such as 0.1 for 10%."));
        }

        if (double.IsNaN(atMost) || atMost < 0 || atMost > 1)
        {
            throw WrongLimit(label, new(nameof(atMost), atMost, "Must be from 0 to 1, such as 0.02 for 2%."));
        }

        if (atMost < atLeast)
        {
            throw WrongLimit(label, new(nameof(atMost), atMost, string.Create(CultureInfo.InvariantCulture, $"Must not be below atLeast, which is {atLeast}.")));
        }

        CurrentExample.Data.Value?.AddLabel(label, condition, atLeast, atMost);
    }

    // In a property, any other exception is a failing example, as if the tested code were wrong.
    private static Exception WrongLimit(string label, ArgumentOutOfRangeException error)
    {
        return CurrentExample.Data.Value is null
            ? error
            : new ConjectureException($"The label \"{label}\" has a wrong limit. {error.Message}", error);
    }

    /// <summary>Counts the examples that get here, or those with the same text. The test output shows their share.</summary>
    /// <remarks>
    /// The text can depend on the input. The output shows a limited number of texts, so use one for each kind of input and not for
    /// each value. Outside of a property test, and for an <c>[Example]</c>, it does nothing.
    /// </remarks>
    /// <param name="label">What to call these examples.</param>
    /// <example>
    /// <code>
    /// [PropertyTest]
    /// public void Total_is_never_negative(Order order)
    /// {
    ///     Property.Label($"paid by {order.Payment}");
    ///     Assert.True(order.Total >= 0);
    /// }
    /// </code>
    /// </example>
    public static void Label(string label)
    {
        Label(label, condition: true, atLeast: 0, atMost: 1);
    }

    /// <summary>
    /// Skips a bug that you know about, so that the test can find the next one. When <paramref name="condition"/> is
    /// <see langword="true"/> and the current example fails, another example is tried instead.
    /// </summary>
    /// <remarks>
    /// Call it before the code that fails. The example still runs, and the test output says how many examples failed with the bug, or
    /// that it may be fixed. Outside of a property test, and for an <c>[Example]</c>, it does nothing.
    /// </remarks>
    /// <param name="description">What to call the bug, such as the number of its issue.</param>
    /// <param name="condition">Whether the current input has the bug. Each failure of this example then counts as the bug.</param>
    /// <example>
    /// <code>
    /// [PropertyTest]
    /// public void Text_survives_a_round_trip(string text)
    /// {
    ///     Property.KnownBug("#123: loses a carriage return", text.Contains('\r'));
    ///     Assert.Equal(text, Parse(Format(text)));
    /// }
    /// </code>
    /// </example>
    public static void KnownBug(string description, bool condition)
    {
        ArgumentException.ThrowIfNullOrEmpty(description);
        CurrentExample.Data.Value?.AddKnownBug(description, condition);
    }

    /// <summary>
    /// Skips a bug that you know by its exception, so that the test can find the next one. When the current example fails and
    /// <paramref name="isBug"/> returns <see langword="true"/>, another example is tried instead.
    /// </summary>
    /// <remarks>
    /// Call it before the code that fails. The test output says how many examples failed with the bug, or that it may be fixed.
    /// Outside of a property test, and for an <c>[Example]</c>, it does nothing.
    /// </remarks>
    /// <param name="description">What to call the bug, such as the number of its issue.</param>
    /// <param name="isBug">Gets what the example threw, and says whether that is the bug. It can look at the input too. For a failure of another method of <see cref="Property"/> in the test, it gets the <see cref="PropertyFailedException"/> and then the exception inside it.</param>
    /// <example>
    /// <code>
    /// Property.KnownBug("#124", exception => exception is IndexOutOfRangeException);
    /// </code>
    /// </example>
    public static void KnownBug(string description, Func<Exception, bool> isBug)
    {
        ArgumentException.ThrowIfNullOrEmpty(description);
        ArgumentNullException.ThrowIfNull(isBug);
        CurrentExample.Data.Value?.AddKnownBug(description, isBug);
    }
}