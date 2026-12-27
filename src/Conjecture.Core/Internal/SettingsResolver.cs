// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Microsoft.Extensions.Logging;

namespace Conjecture.Internal;

internal static class SettingsResolver
{
    /// <summary>Settings for one test: the test's own values win over the assembly attribute, which wins over the defaults.</summary>
    internal static ConjectureSettings Resolve(MethodInfo testMethod, SettingsOverrides testLevel, ILogger logger)
    {
        // For an inherited test, the assembly of the class that runs decides, not the base class's.
        var testClass = testMethod.ReflectedType ?? testMethod.DeclaringType;
        var settings = Resolve(testClass?.Assembly.GetCustomAttribute<ConjectureSettingsAttribute>(), testLevel, logger);
        return settings with { Test = testMethod, TestName = testMethod.Name, TestClassName = testClass?.FullName };
    }

    /// <summary>Settings for a property without a test attribute: those of the assembly attribute, or else the defaults.</summary>
    internal static ConjectureSettings Resolve(Assembly assembly)
    {
        return assembly.GetCustomAttribute<ConjectureSettingsAttribute>()?.Apply(new()) ?? new();
    }

    internal static ConjectureSettings Resolve(ConjectureSettingsAttribute? assemblyLevel, SettingsOverrides testLevel, ILogger logger)
    {
        ConjectureSettings defaults = new() { Logger = logger };
        return testLevel.Apply(assemblyLevel?.Apply(defaults) ?? defaults);
    }
}
