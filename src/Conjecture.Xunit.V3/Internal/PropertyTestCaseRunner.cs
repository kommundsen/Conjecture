// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Xunit.Sdk;
using Xunit.v3;

namespace Conjecture.Internal;

/// <summary>
/// Reports the start and the end of a property's test case like xUnit does for a fact. Without that,
/// Microsoft.Testing.Platform doesn't show the output of the test.
/// </summary>
internal sealed class PropertyTestCaseRunner : XunitTestCaseRunnerBase<XunitTestCaseRunnerContext, IXunitTestCase, IXunitTest>
{
    internal static PropertyTestCaseRunner Instance { get; } = new();

    internal async ValueTask<RunSummary> RunAsync(XunitTestCaseRunnerContext context)
    {
        await context.InitializeAsync();
        return await Run(context);
    }

    protected override ValueTask<RunSummary> RunTest(XunitTestCaseRunnerContext ctxt, IXunitTest test)
    {
        return PropertyTestRunner.Instance.Run(
            test, ctxt.MessageBus, ctxt.ConstructorArguments, ctxt.ExplicitOption, ctxt.Aggregator.Clone(), ctxt.CancellationTokenSource,
            ctxt.ParallelMode, ctxt.Scheduler, ctxt.BeforeAfterTestAttributes, ctxt.CaseFixtureMappings);
    }
}
