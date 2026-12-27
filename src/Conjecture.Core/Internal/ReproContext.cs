// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

namespace Conjecture.Internal;

internal sealed record ReproContext(
    Type TestClass,
    MethodInfo Method,
    IReadOnlyList<object?> Arguments,
    ulong? Seed,
    TestFramework Framework,
    DateTimeOffset GeneratedAt,
    Exception? Failure = null)
{
    internal bool IsAsync => TestCaseHelper.IsAsyncReturnType(Method.ReturnType);

    internal bool ReturnsBool => TestCaseHelper.ReturnsBool(Method.ReturnType);

    /// <summary>The name of the file and of the class in it. Has the time in it, so that a project can hold several of them.</summary>
    internal string Name => $"{TestClass.Name}_{Method.Name}_{GeneratedAt:yyyyMMddHHmmss}";
}
