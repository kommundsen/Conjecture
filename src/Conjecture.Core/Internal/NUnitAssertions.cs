// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Conjecture.Internal;

/// <summary>
/// NUnit adds each failed assertion to the result of the running test, also when something catches the exception. A property
/// that fails while it shrinks would show all of them, so this takes back the ones of an example that threw.
/// </summary>
/// <remarks>Uses reflection, because <see cref="Property"/> also runs in tests that don't use the NUnit adapter.</remarks>
internal static class NUnitAssertions
{
    private static readonly Lazy<Func<IList?>?> FindFailed = new(Bind);

    /// <summary>The failed assertions of the running test, or <see langword="null"/> if NUnit doesn't run it.</summary>
    internal static IList? Failed => FindFailed.Value?.Invoke();

    /// <summary>Removes the assertions that were added to <paramref name="failed"/> after it had <paramref name="count"/>.</summary>
    internal static void TakeBack(IList? failed, int count)
    {
        for (var i = (failed?.Count ?? 0) - 1; i >= count; i--)
        {
            failed!.RemoveAt(i);
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Without these members, the message only gets longer.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Without these members, the message only gets longer.")]
    private static Func<IList?>? Bind()
    {
        var framework = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(static a => a.GetName().Name == "nunit.framework");
        var current = framework?.GetType("NUnit.Framework.Internal.TestExecutionContext")
            ?.GetProperty("CurrentContext", BindingFlags.Public | BindingFlags.Static);
        var result = current?.PropertyType.GetProperty("CurrentResult");

        // The public property AssertionResults only gives a list that can't be changed.
        var assertions = result?.PropertyType.GetField("_assertionResults", BindingFlags.NonPublic | BindingFlags.Instance);
        return assertions is null
            ? null
            : () => current!.GetValue(null) is { } context && result!.GetValue(context) is { } testResult
                ? assertions.GetValue(testResult) as IList
                : null;
    }
}
