// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;

using Xunit.Sdk;
using Xunit.v3;

namespace Conjecture.Xunit.V3.Internal;

internal sealed class PropertyTestCaseDiscoverer : IXunitTestCaseDiscoverer
{
    public ValueTask<IReadOnlyCollection<IXunitTestCase>> Discover(
        ITestFrameworkDiscoveryOptions discoveryOptions,
        IXunitTestMethod testMethod,
        IFactAttribute factAttribute)
    {
        var propTest = (IPropertyTest)factAttribute;
        var attr = (PropertyAttribute)factAttribute;

        var maxExamples = propTest.MaxExamples > 0 ? propTest.MaxExamples : 100;
        ulong? seed = propTest.Seed != 0UL ? propTest.Seed : null;
        var database = propTest.Database;
        var maxStrategyRejections = propTest.MaxStrategyRejections > 0 ? propTest.MaxStrategyRejections : 5;
        var deadlineMs = propTest.DeadlineMs;
        var targeting = propTest.Targeting;
        var targetingProportion = propTest.TargetingProportion;
        var reproExport = factAttribute as IReproductionExport;
        var exportReproductionOnFailure = reproExport?.ExportReproductionOnFailure ?? false;
        var reproductionOutputPath = reproExport?.ReproductionOutputPath ?? ".conjecture/repros/";

        var displayName = testMethod.GetDisplayName(attr.DisplayName ?? testMethod.Method.Name, null, null, null);
        var uniqueID = testMethod.UniqueID;

        IReadOnlyCollection<IXunitTestCase> testCases = [new PropertyTestCase(
            testMethod,
            displayName,
            uniqueID,
            attr.Explicit,
            attr.SkipExceptions,
            attr.Skip,
            attr.SkipType,
            attr.SkipUnless,
            attr.SkipWhen,
            null,
            null,
            null,
            null,
            maxExamples,
            seed,
            database,
            maxStrategyRejections,
            deadlineMs,
            targeting,
            targetingProportion,
            exportReproductionOnFailure,
            reproductionOutputPath)];

        return ValueTask.FromResult(testCases);
    }
}