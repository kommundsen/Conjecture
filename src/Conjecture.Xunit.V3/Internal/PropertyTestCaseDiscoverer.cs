// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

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
        var attr = (PropertyAttribute)factAttribute;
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
            null)];

        return ValueTask.FromResult(testCases);
    }
}