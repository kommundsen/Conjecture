// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

/// <summary>
/// Verifies that a test class gets an <see cref="ITestOutputHelper"/> through its constructor.
/// </summary>
public sealed class XunitV3ReportingOutputHelperTests(ITestOutputHelper output)
{
    private readonly ITestOutputHelper output = output;

    [PropertyTest(MaxExamples = 1, Seed = 1)]
    public void Property_WithOutputHelper_OutputHelperInjected_WritesWithoutThrowing(int x)
    {
        output.WriteLine($"Generated x = {x}");
    }
}