// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Marks a property in the playground. Looks like the attribute of the packages for test frameworks.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PropertyTestAttribute : Attribute
{
    internal SettingsOverrides Overrides { get; } = new() { SaveExamples = false };

    /// <summary>The number of examples to try.</summary>
    public int MaxExamples
    {
        get => Overrides.MaxExamples ?? 100;
        set => Overrides.MaxExamples = value;
    }

    /// <summary>Makes every run try the same examples.</summary>
    public ulong Seed
    {
        get => Overrides.Seed ?? 0;
        set => Overrides.Seed = value;
    }

    /// <summary>Whether to try the constants in the code that a test calls.</summary>
    public bool UseCodeConstants
    {
        get => Overrides.UseCodeConstants ?? true;
        set => Overrides.UseCodeConstants = value;
    }

    /// <summary>Whether to say in the failure message which other values fail.</summary>
    public bool ExplainFailures
    {
        get => Overrides.ExplainFailures ?? true;
        set => Overrides.ExplainFailures = value;
    }
}
