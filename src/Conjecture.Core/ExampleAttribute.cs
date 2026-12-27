// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>
/// Arguments to run a property with, before the generated ones. An attribute can't hold every type, so write a <see cref="decimal"/>
/// as a number or text, a date or another type with a <c>Parse</c> method as text, and a collection as an array. For records, use
/// <see cref="ExamplesFromMethodAttribute"/>.
/// </summary>
/// <example><code>[Example("2026-02-28", 9.99, new[] { 1, 2, 3 })]</code></example>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class ExampleAttribute(params object?[]? arguments) : Attribute
{
    /// <summary>Makes an example with one argument, an array of strings.</summary>
    // Without it, C# takes the array for the arguments, and then refuses it.
    public ExampleAttribute(string?[]? argument)
        : this(new object?[] { argument })
    {
    }

    /// <summary>The argument values to pass to the test method.</summary>
    public object?[] Arguments { get; } = arguments ?? [null]; // [Example(null)] means one null, but C# passes no array.
}