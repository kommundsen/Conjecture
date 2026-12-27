// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>
/// Runs a property with the examples that a method gives, before the generated ones. Use it for values that
/// <see cref="ExampleAttribute"/> can't hold, such as records.
/// </summary>
/// <param name="methodName">
/// The name of a static method without parameters on the test class. It returns <c>IEnumerable&lt;T&gt;</c> for a property with one
/// parameter, and an <c>IEnumerable</c> of tuples for one with several.
/// </param>
/// <example>
/// <code>
/// [PropertyTest]
/// [ExamplesFromMethod(nameof(Discounts))]
/// public void Discount_lowers_the_total(Order order, decimal discount) { ... }
///
/// private static IEnumerable&lt;(Order, decimal)&gt; Discounts() =&gt; [(new Order("A1", 100), 0.5m)];
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class ExamplesFromMethodAttribute(string methodName) : Attribute
{
    /// <summary>The name of the static method to invoke.</summary>
    public string MethodName => methodName;
}