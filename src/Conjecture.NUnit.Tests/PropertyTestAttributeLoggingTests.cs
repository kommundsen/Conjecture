// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using NUnit.Framework;

namespace Conjecture.NUnit.Tests;

/// <summary>
/// Verifies that [PropertyTest] auto-wires TestContext.Out to ILogger.
/// </summary>
[TestFixture]
public class PropertyTestAttributeLoggingTests
{
    /// <summary>
    /// Integration test: [PropertyTest] on an NUnit test must not crash and should
    /// route Conjecture logs to TestContext.Out.
    /// </summary>
    [PropertyTest(MaxExamples = 5, Seed = 1UL)]
#pragma warning disable IDE0060
    public void Property_WithTestContextOut_PassesWithoutException(int x)
    {
    }
#pragma warning restore IDE0060

    /// <summary>
    /// Unit-level: TestOutputLogger writes what was tested to a writeLine action.
    /// </summary>
    [Test]
    public async Task TestRunner_WithTestContextOutLogger_LogsWhatWasTested()
    {
        List<string> lines = [];
        var logger = TestOutputLogger.FromWriteLine(lines.Add);
        ConjectureSettings settings = new() { MaxExamples = 5, Seed = 1UL, Logger = logger };

        await TestRunner.Run(settings, _ => { });

        foreach (var line in lines)
        {
            TestContext.Out.WriteLine(line);
        }

        Assert.That(lines, Has.Some.Contains("Tested "));
    }

    [Test]
    public void FindWarning_InATest_FindsHowNUnitShowsOne()
    {
        Assert.That(TestOutput.FindWarning(), Is.Not.Null);
    }

    /// <summary>
    /// Unit-level: TestRunner with null writeLine (FromWriteLine(null)) does not throw.
    /// </summary>
    [Test]
    public async Task TestRunner_WithNullWriteLine_DoesNotThrow()
    {
        var logger = TestOutputLogger.FromWriteLine(null);
        ConjectureSettings settings = new() { MaxExamples = 5, Seed = 1UL, Logger = logger };

        await TestRunner.Run(settings, _ => { });
    }
}