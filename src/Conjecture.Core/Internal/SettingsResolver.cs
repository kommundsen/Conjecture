// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Reflection;

using Microsoft.Extensions.Logging;

namespace Conjecture.Internal;

internal static class SettingsResolver
{
    private const string DurationVariable = "CONJECTURE_DURATION_SECONDS";

    /// <summary>Settings for one test: the test's own values win over the assembly attribute, which wins over the defaults.</summary>
    internal static ConjectureSettings Resolve(MethodInfo testMethod, SettingsOverrides testLevel, ILogger logger)
    {
        // For an inherited test, the assembly of the class that runs decides, not the base class's.
        var testClass = testMethod.ReflectedType ?? testMethod.DeclaringType;
        var settings = Resolve(testClass?.Assembly.GetCustomAttribute<ConjectureSettingsAttribute>(), testLevel, logger);
        return WithDuration(settings, Environment.GetEnvironmentVariable(DurationVariable)) with { Test = testMethod, TestName = testMethod.Name, TestClassName = testClass?.FullName };
    }

    /// <summary>
    /// Settings for a property without a test attribute: <paramref name="settings"/>, or those of the first assembly with the
    /// attribute, or else the defaults. A property inside another one runs once for each example of that, so only its own
    /// settings give it a duration, a time limit or a logger. It also ends when the time of the other one is up.
    /// </summary>
    internal static ConjectureSettings Resolve(ConjectureSettings? settings, params IEnumerable<Assembly> assemblies)
    {
        var isInside = CurrentExample.Data.Value is not null;
        if (settings is null)
        {
            var attribute = assemblies.Select(static assembly => assembly.GetCustomAttribute<ConjectureSettingsAttribute>())
                .FirstOrDefault(static attribute => attribute is not null);
            settings = attribute?.Apply(new()) ?? new();
            settings = isInside ? settings with { Duration = null, TimeLimit = null } : settings;
        }

        if (isInside)
        {
            return settings;
        }

        settings = settings.ChosenLogger is null ? settings with { Logger = TestOutput.CreateLogger() } : settings;
        return WithDuration(settings, Environment.GetEnvironmentVariable(DurationVariable));
    }

    /// <summary>
    /// The variable wins, because it's there to change a run without changing the code. A time limit would cut that run short, so it doesn't
    /// count then.
    /// </summary>
    internal static ConjectureSettings WithDuration(ConjectureSettings settings, string? variable)
    {
        return string.IsNullOrWhiteSpace(variable) ? settings
            : int.TryParse(variable, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds > 0
                ? settings with { Duration = TimeSpan.FromSeconds(seconds), TimeLimit = null }
                : throw new ConjectureException($"The environment variable {DurationVariable} is \"{variable}\", but must be a whole number of seconds, 1 or more.");
    }

    internal static ConjectureSettings Resolve(ConjectureSettingsAttribute? assemblyLevel, SettingsOverrides testLevel, ILogger logger)
    {
        ConjectureSettings defaults = new() { Logger = logger };
        return testLevel.Apply(assemblyLevel?.Apply(defaults) ?? defaults);
    }
}
