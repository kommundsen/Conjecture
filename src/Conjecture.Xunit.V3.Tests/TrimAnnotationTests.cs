// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

using Conjecture.Internal;

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

public class TrimAnnotationTests
{
    [Fact]
    public void PropertyTestCase_Run_HasRequiresDynamicCode()
    {
        var method = typeof(PropertyTestCase)
            .GetMethod(nameof(PropertyTestCase.Run));

        Assert.NotNull(method);
        var attr =
            method.GetCustomAttribute<RequiresDynamicCodeAttribute>();

        Assert.NotNull(attr);
    }
}