// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Core.Internal;
using Conjecture.NUnit.Internal;

using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Builders;
using NUnit.Framework.Internal.Commands;

namespace Conjecture.NUnit;

/// <summary>Marks a method as a Conjecture property-based test (NUnit).</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class PropertyAttribute : global::NUnit.Framework.NUnitAttribute, ITestBuilder, IImplyFixture, IWrapTestMethod, IPropertyTest, IReproductionExport
{
    internal SettingsOverrides Overrides { get; } = new();

    /// <summary>Maximum number of examples to generate. Defaults to 100.</summary>
    public int MaxExamples
    {
        get => Overrides.MaxExamples ?? 100;
        set => Overrides.MaxExamples = value;
    }

    /// <summary>Fixed seed for deterministic runs. When not set, each run uses a random seed.</summary>
    public ulong Seed
    {
        get => Overrides.Seed ?? 0UL;
        set => Overrides.Seed = value;
    }

    /// <summary>Whether to use the example database. Defaults to <see langword="true"/>.</summary>
    public bool Database
    {
        get => Overrides.Database ?? true;
        set => Overrides.Database = value;
    }

    /// <summary>Maximum number of times a strategy may reject a value. Defaults to 5.</summary>
    public int MaxStrategyRejections
    {
        get => Overrides.MaxStrategyRejections ?? 5;
        set => Overrides.MaxStrategyRejections = value;
    }

    /// <summary>Deadline for each test run in milliseconds. 0 means no deadline.</summary>
    public int DeadlineMs
    {
        get => Overrides.DeadlineMs ?? 0;
        set => Overrides.DeadlineMs = value;
    }

    /// <summary>Whether to run a targeting phase after generation. Defaults to <see langword="true"/>.</summary>
    public bool Targeting
    {
        get => Overrides.Targeting ?? true;
        set => Overrides.Targeting = value;
    }

    /// <summary>Fraction of MaxExamples budget allocated to the targeting phase. Defaults to 0.5.</summary>
    public double TargetingProportion
    {
        get => Overrides.TargetingProportion ?? 0.5;
        set => Overrides.TargetingProportion = value;
    }

    /// <summary>Whether to export a reproduction file on test failure. Defaults to <see langword="false"/>.</summary>
    public bool ExportReproductionOnFailure
    {
        get => Overrides.ExportReproductionOnFailure ?? false;
        set => Overrides.ExportReproductionOnFailure = value;
    }

    /// <summary>Output path for exported reproduction files. Defaults to <c>.conjecture/repros/</c>.</summary>
    public string ReproductionOutputPath
    {
        get => Overrides.ReproductionOutputPath ?? ".conjecture/repros/";
        set => Overrides.ReproductionOutputPath = value;
    }

    /// <inheritdoc/>
    IEnumerable<TestMethod> ITestBuilder.BuildFrom(IMethodInfo method, Test? suite)
    {
        NUnitTestCaseBuilder builder = new();
        // Supply default args so NUnitTestCaseBuilder doesn't mark the test NotRunnable.
        // PropertyTestCommand.Execute ignores these and generates values via strategy resolver.
        var paramInfos = method.GetParameters();
        var dummyArgs = new object?[paramInfos.Length];
        for (var i = 0; i < paramInfos.Length; i++)
        {
            var paramType = paramInfos[i].ParameterInfo.ParameterType;
            dummyArgs[i] = paramType.IsValueType ? Activator.CreateInstance(paramType) : null;
        }
        TestCaseParameters parameters = new(dummyArgs);
        if (ReturnsValue(method.ReturnType.Type))
        {
            // NUnit rejects a test that returns a value unless a result is expected.
            // PropertyTestCommand checks the real result, so this value is never compared.
            parameters.ExpectedResult = true;
        }

        yield return builder.BuildTestMethod(method, suite, parameters);
    }

    private static bool ReturnsValue(Type returnType)
    {
        return returnType != typeof(void) && returnType != typeof(Task) && returnType != typeof(ValueTask);
    }

    /// <inheritdoc/>
    TestCommand ICommandWrapper.Wrap(TestCommand command) => new PropertyTestCommand(command, Overrides);
}