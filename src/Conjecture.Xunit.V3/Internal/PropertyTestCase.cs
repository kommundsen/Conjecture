// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;

using Xunit.Sdk;
using Xunit.v3;

namespace Conjecture.Internal;

internal sealed class PropertyTestCase : XunitTestCase, ISelfExecutingXunitTestCase
{
    [Obsolete("For deserialization only", error: false)]
    public PropertyTestCase() { }

    internal PropertyTestCase(
        IXunitTestMethod testMethod,
        string testCaseDisplayName,
        string uniqueID,
        bool @explicit,
        Type[]? skipExceptions,
        string? skipReason,
        Type? skipType,
        string? skipUnless,
        string? skipWhen,
        Dictionary<string, HashSet<string>>? traits,
        object[]? testMethodArguments,
        string? sourceFilePath,
        int? sourceLineNumber,
        int timeout)
        : base(testMethod, testCaseDisplayName, uniqueID, @explicit, skipExceptions,
               skipReason, skipType, skipUnless, skipWhen, traits,
               testMethodArguments, sourceFilePath, sourceLineNumber, timeout)
    {
    }

    [RequiresDynamicCode("xUnit test execution invokes test methods via reflection.")]
    [RequiresUnreferencedCode("xUnit test execution accesses type and method metadata that may be trimmed.")]
    public async ValueTask<RunSummary> Run(
        ExplicitOption explicitOption,
        IMessageBus messageBus,
        object?[] constructorArguments,
        ExceptionAggregator aggregator,
        CancellationTokenSource cancellationTokenSource,
        ParallelMode parallelMode,
        ExecutionScheduler scheduler,
        FixtureMappingManager methodFixtureMappings)
    {
        await using XunitTestCaseRunnerContext context = new(
            this, await CreateTests(), explicitOption, messageBus, aggregator, TestCaseDisplayName, SkipReason, cancellationTokenSource,
            parallelMode, scheduler, constructorArguments, methodFixtureMappings);
        return await PropertyTestCaseRunner.Instance.RunAsync(context);
    }
}