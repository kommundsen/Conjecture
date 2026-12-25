// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

using Conjecture.Core.Internal;
using Conjecture.Xunit.V3.Internal;

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

public class TrimAnnotationTests
{
    [Fact]
    public void SharedParameterStrategyResolver_Resolve_HasRequiresUnreferencedCode()
    {
        MethodInfo? method = typeof(SharedParameterStrategyResolver)
            .GetMethod("Resolve", BindingFlags.NonPublic | BindingFlags.Static);

        Assert.NotNull(method);
        RequiresUnreferencedCodeAttribute? attr =
            method.GetCustomAttribute<RequiresUnreferencedCodeAttribute>();

        Assert.NotNull(attr);
    }

    [Fact]
    public void PropertyTestCase_Run_HasRequiresDynamicCode()
    {
        MethodInfo? method = typeof(PropertyTestCase)
            .GetMethod(nameof(PropertyTestCase.Run));

        Assert.NotNull(method);
        RequiresDynamicCodeAttribute? attr =
            method.GetCustomAttribute<RequiresDynamicCodeAttribute>();

        Assert.NotNull(attr);
    }
}