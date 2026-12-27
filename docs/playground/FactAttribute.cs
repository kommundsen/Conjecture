// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Xunit;

/// <summary>Marks a test that runs once, for <c>Property.ForAll</c> and <c>Property.ForAllParallel</c>. Looks like the attribute of xUnit.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class FactAttribute : Attribute;
