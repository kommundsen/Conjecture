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
public sealed partial class PropertyTestAttribute([CallerFilePath] string sourceFilePath = "") : global::NUnit.Framework.NUnitAttribute, ITestBuilder, IImplyFixture, IWrapTestMethod, IWrapSetUpTearDown, IPropertyTest, IReproductionExport
{
    private static readonly ConditionalWeakTable<Test, ExampleCommand> Examples = [];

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