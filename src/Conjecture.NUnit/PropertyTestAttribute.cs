// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

using Conjecture.Internal;

using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Builders;
using NUnit.Framework.Internal.Commands;

namespace Conjecture;

/// <summary>Marks a method as a Conjecture property-based test (NUnit).</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class PropertyTestAttribute([CallerFilePath] string sourceFilePath = "") : global::NUnit.Framework.NUnitAttribute, ITestBuilder, IImplyFixture, IWrapTestMethod, IWrapSetUpTearDown, IPropertyTest, IReproductionExport
{
    private static readonly ConditionalWeakTable<Test, ExampleCommand> Examples = [];

    internal SettingsOverrides Overrides { get; } = new();

    /// <summary>Maximum number of examples to generate. Defaults to 100.</summary>
    public int MaxExamples
    {
        get => Overrides.MaxExamples ?? 100;
        set => Overrides.MaxExamples = value;
    }

    /// <summary>
    /// How long to run the test in seconds. The usual run is repeated with new seeds until the time is up or an example fails.
    /// 0, the default, means one run. The environment variable <c>CONJECTURE_DURATION_SECONDS</c> wins over this value.
    /// </summary>
    public int DurationSeconds
    {
        get => Overrides.DurationSeconds ?? 0;
        set => Overrides.DurationSeconds = value;
    }

    /// <summary>
    /// How long the whole test may take in seconds, together with shrinking. When the time is up, a test without a failure passes with the
    /// examples it has tested, at least one, and writes a warning. An example that already runs isn't stopped: set
    /// <see cref="DeadlineMilliseconds"/> for that. 0, the default, means no limit. The environment variable
    /// <c>CONJECTURE_DURATION_SECONDS</c> turns the limit off.
    /// </summary>
    public int TimeLimitSeconds
    {
        get => Overrides.TimeLimitSeconds ?? 0;
        set => Overrides.TimeLimitSeconds = value;
    }

    /// <summary>Fixed seed for deterministic runs. When not set, each run uses a random seed.</summary>
    public ulong Seed
    {
        get => Overrides.Seed ?? 0UL;
        set => Overrides.Seed = value;
    }

    /// <summary>Whether to use the example database. Defaults to <see langword="true"/>.</summary>
    public bool SaveExamples
    {
        get => Overrides.SaveExamples ?? true;
        set => Overrides.SaveExamples = value;
    }

    /// <summary>Deadline for each example in milliseconds. 0 means no deadline.</summary>
    public int DeadlineMilliseconds
    {
        get => Overrides.DeadlineMilliseconds ?? 0;
        set => Overrides.DeadlineMilliseconds = value;
    }

    /// <summary>
    /// How much memory an example may allocate in megabytes. Memory that is freed again counts too, and memory outside of .NET doesn't.
    /// 0, the default, means no limit.
    /// </summary>
    public int MemoryLimitMegabytes
    {
        get => Overrides.MemoryLimitMegabytes ?? 0;
        set => Overrides.MemoryLimitMegabytes = value;
    }

    /// <summary>Whether to run a targeting phase after generation. Defaults to <see langword="true"/>.</summary>
    public bool UseTargeting
    {
        get => Overrides.UseTargeting ?? true;
        set => Overrides.UseTargeting = value;
    }

    /// <summary>Fraction of MaxExamples budget allocated to the targeting phase. Defaults to 0.5.</summary>
    public double TargetingProportion
    {
        get => Overrides.TargetingProportion ?? 0.5;
        set => Overrides.TargetingProportion = value;
    }

    /// <summary>Whether to say in the failure message which other values fail. Runs a failing test up to a few hundred more times, for at most 2 seconds. Defaults to <see langword="true"/>.</summary>
    public bool ExplainFailures
    {
        get => Overrides.ExplainFailures ?? true;
        set => Overrides.ExplainFailures = value;
    }

    /// <summary>Whether to look for other bugs after the first failing example, and report up to 5 different failures. A failing test then runs its other examples too, for at most 5 seconds. Defaults to <see langword="true"/>.</summary>
    public bool ReportMultipleBugs
    {
        get => Overrides.ReportMultipleBugs ?? true;
        set => Overrides.ReportMultipleBugs = value;
    }

    /// <summary>Whether to try the constants in the code that a test calls, such as 4096 for <c>if (size == 4096)</c>. Defaults to <see langword="true"/>.</summary>
    public bool UseCodeConstants
    {
        get => Overrides.UseCodeConstants ?? true;
        set => Overrides.UseCodeConstants = value;
    }

    /// <summary>Whether to export a reproduction file on test failure. Defaults to <see langword="false"/>.</summary>
    public bool ExportReproduction
    {
        get => Overrides.ExportReproduction ?? false;
        set => Overrides.ExportReproduction = value;
    }

    /// <summary>
    /// Folder for exported reproduction files. A relative path starts at the project folder of the tests. The project also compiles the files,
    /// unless a folder in the path starts with a dot. Defaults to <c>.conjecture/repros/</c>.
    /// </summary>
    public string ReproductionPath
    {
        get => Overrides.ReproductionPath ?? ".conjecture/repros/";
        set => Overrides.ReproductionPath = value;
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
        // Without a name, NUnit shows the default args as if the test ran with them.
        TestCaseParameters parameters = new(dummyArgs) { TestName = method.Name };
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
    TestCommand ICommandWrapper.Wrap(TestCommand command)
    {
        // NUnit asks twice: first for the test method alone, and then for the method with its setup and cleanup.
        if (Examples.TryGetValue(command.Test, out _))
        {
            Examples.Remove(command.Test);
            return new PropertyTestCommand(command, Overrides, sourceFilePath);
        }

        ExampleCommand example = new(command);
        Examples.Add(command.Test, example);
        return example;
    }
}