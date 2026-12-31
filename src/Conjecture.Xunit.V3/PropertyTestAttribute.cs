// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

using Xunit;
using Xunit.v3;

namespace Conjecture;

/// <summary>Marks a method as a Conjecture property-based test (xUnit v3).</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
[XunitTestCaseDiscovererAttribute(typeof(Internal.PropertyTestCaseDiscoverer))]
public sealed partial class PropertyTestAttribute(
    [CallerFilePath] string sourceFilePath = "",
    [CallerLineNumber] int sourceLineNumber = -1) : FactAttribute(sourceFilePath, sourceLineNumber), IPropertyTest, IReproductionExport;