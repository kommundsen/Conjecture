// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.MSTest.Tests;

/// <summary>
/// Verifies that [PropertyTest] auto-wires Console.WriteLine to ILogger (captured by MSTest).
/// </summary>
[TestClass]
public class PropertyTestAttributeLoggingTests
{
    /// <summary>
    /// Integration test: [PropertyTest] on an MSTest class must not crash and should
    /// route Conjecture logs to Console.WriteLine (captured by MSTest's CaptureTraceOutput).
    /// </summary>
    [PropertyTest(MaxExamples = 5, Seed = 1UL)]
#pragma warning disable IDE0060
    public void Property_WithConsoleWriteLine_PassesWithoutException(int x)
    {
    }
#pragma warning restore IDE0060

    /// <summary>
    /// Unit-level: TestOutputLogger writes what was tested to a writeLine action.
    /// </summary>
    [TestMethod]
    public async Task TestRunner_WithConsoleWriteLineLogger_LogsWhatWasTested()
    {
        List<string> lines = [];
        var logger = TestOutputLogger.FromWriteLine(lines.Add);
        ConjectureSettings settings = new() { MaxExamples = 5, Seed = 1UL, Logger = logger };

        await TestRunner.Run(settings, _ => { });

        foreach (var line in lines)
        {
            Console.WriteLine(line);
        }

        Assert.IsTrue(lines.Any(l => l.Contains("Tested ")));
    }

    [TestMethod]
    public void FindWarning_InATest_FindsHowMSTestShowsOne()
    {
        Assert.IsNotNull(TestOutput.FindWarning());
    }

    /// <summary>
    /// Unit-level: TestRunner with null writeLine (FromWriteLine(null)) does not throw.
    /// </summary>
    [TestMethod]
    public async Task TestRunner_WithNullWriteLine_DoesNotThrow()
    {
        var logger = TestOutputLogger.FromWriteLine(null);
        ConjectureSettings settings = new() { MaxExamples = 5, Seed = 1UL, Logger = logger };

        await TestRunner.Run(settings, _ => { });
    }
}