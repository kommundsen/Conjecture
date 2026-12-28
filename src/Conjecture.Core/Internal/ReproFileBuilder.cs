// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

using Microsoft.Extensions.Logging;

namespace Conjecture.Internal;

internal static class ReproFileBuilder
{
    private const string Indent = "        ";

    /// <summary>Writes a file for each different failure of a property if the settings ask for one. An error only goes to the log, so that the failure itself is shown.</summary>
    [RequiresUnreferencedCode("Resolves parameter strategies by Type, which may be trimmed.")]
    internal static void Export(
        TestRunResult result, ConjectureSettings settings, Type testClass, MethodInfo method, TestFramework framework)
    {
        if (!settings.ExportReproduction)
        {
            return;
        }

        var generatedAt = DateTimeOffset.UtcNow;
        var number = 1;
        foreach (var failure in result.OtherFailures.Prepend(result))
        {
            Export(failure, settings, testClass, method, framework, generatedAt, number++);
        }
    }

    [RequiresUnreferencedCode("Resolves parameter strategies by Type, which may be trimmed.")]
    private static void Export(
        TestRunResult result, ConjectureSettings settings, Type testClass, MethodInfo method, TestFramework framework, DateTimeOffset generatedAt, int number)
    {
        try
        {
            var arguments = TestCaseHelper.Replay(result.Counterexample!, method.GetParameters()).ConvertAll(static object? (a) => a.Value);
            ReproContext context = new(testClass, method, arguments, result.Seed, framework, generatedAt, result.Failure, number);
            var folder = ExampleLocator.InProjectFolder(testClass, settings.ReproductionPath);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, $"{context.Name}.cs"), Build(context));
        }
        catch (Exception ex)
        {
            settings.Logger.LogError(ex, "Failed to write the reproduction file");
        }
    }

    [RequiresUnreferencedCode("Reads the constructors and properties of a type, which may be trimmed.")]
    internal static string Build(ReproContext context)
    {
        StringBuilder sb = new();
        AppendFileHeader(sb, context.Seed, context.GeneratedAt);
        if (context.Arguments.Any(static a => a is FailedValue))
        {
            AppendFailedGeneration(sb, context);
        }
        else
        {
            AppendTest(sb, context);
        }

        return sb.ToString();
    }

    [RequiresUnreferencedCode("Reads the constructors and properties of a type, which may be trimmed.")]
    private static void AppendTest(StringBuilder sb, ReproContext context)
    {
        CSharpLiteral literal = new();
        StringBuilder body = new();
        var parameters = context.Method.GetParameters();
        foreach (var (parameter, value) in parameters.Zip(context.Arguments))
        {
            var expression = literal.Of(value, parameter.ParameterType);
            if (expression is null)
            {
                AppendComment(body, $"TODO: make this value: {ValueDisplay.Format(value)}", Indent);
            }

            body.AppendLine($"{Indent}{literal.Name(parameter.ParameterType)} {parameter.Name} = {expression ?? "default!"};");
        }

        var target = context.Method.IsStatic ? literal.Name(context.TestClass) : MakeInstance(body, literal, context.TestClass);
        var call = $"{(context.IsAsync ? "await " : "")}{target}.{context.Method.Name}({string.Join(", ", parameters.Select(static p => p.Name))})";
        body.AppendLine($"{Indent}{(context.ReturnsBool ? GetTrueAssertion(context.Framework, call) : $"{call};")}");

        var (frameworkNamespace, classAttribute, testAttribute) = context.Framework switch
        {
            TestFramework.NUnit => ("NUnit.Framework", "[TestFixture]", "[Test]"),
            TestFramework.MSTest => ("Microsoft.VisualStudio.TestTools.UnitTesting", "[TestClass]", "[TestMethod]"),
            _ => ("Xunit", null, "[Fact]"),
        };
        IEnumerable<string> usings = [.. literal.Usings, frameworkNamespace, .. context.IsAsync ? ["System.Threading.Tasks"] : Array.Empty<string>()];

        sb.AppendLine();
        foreach (var name in usings.Distinct().OrderBy(static u => u.StartsWith("static ", StringComparison.Ordinal)).ThenBy(static u => u, StringComparer.Ordinal))
        {
            sb.AppendLine($"using {name};");
        }

        sb.AppendLine();
        if (classAttribute is not null)
        {
            sb.AppendLine(classAttribute);
        }

        sb.AppendLine($"public class {context.Name}");
        sb.AppendLine("{");
        sb.AppendLine($"    {testAttribute}");
        sb.AppendLine($"    public {(context.IsAsync ? "async Task" : "void")} Counterexample()");
        sb.AppendLine("    {");
        sb.Append(body);
        sb.AppendLine("    }");
        sb.AppendLine("}");
    }

    [RequiresUnreferencedCode("Reads the constructors of a type, which may be trimmed.")]
    private static string MakeInstance(StringBuilder body, CSharpLiteral literal, Type testClass)
    {
        var parameters = testClass.GetConstructors().FirstOrDefault()?.GetParameters() ?? [];
        if (parameters.Length > 0)
        {
            AppendComment(body, "TODO: pass what the constructor needs", Indent);
        }

        return $"new {literal.Name(testClass)}({string.Join(", ", parameters.Select(p => $"default({literal.Name(p.ParameterType)})!"))})";
    }

    private static string GetTrueAssertion(TestFramework framework, string expression)
    {
        return framework switch
        {
            TestFramework.NUnit => $"Assert.That({expression}, Is.True);",
            TestFramework.MSTest => $"Assert.IsTrue({expression});",
            _ => $"Assert.True({expression});",
        };
    }

    private static void AppendFileHeader(StringBuilder sb, ulong? seed, DateTimeOffset generatedAt)
    {
        var os = RuntimeInformation.OSDescription;
        var dotnet = Environment.Version.ToString();
        var arch = RuntimeInformation.ProcessArchitecture.ToString();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine($"// Generated: {generatedAt:O}");
        sb.AppendLine(seed is null ? "// Seed: none, the example was saved by an earlier run" : $"// Seed: 0x{seed:X}");
        sb.AppendLine($"// OS: {os}");
        sb.AppendLine($"// .NET: {dotnet}");
        sb.AppendLine($"// Arch: {arch}");
    }

    /// <summary>When a strategy or a state machine throws, there is no value that a test could pass to the property.</summary>
    private static void AppendFailedGeneration(StringBuilder sb, ReproContext context)
    {
        AppendComment(sb, "");
        AppendComment(sb, $"{context.TestClass.Name}.{context.Method.Name} failed while its arguments were generated, so no test can call it with them.");
        AppendComment(sb, context.Seed is { } seed
            ? $"To repeat the failure, use [PropertyTest(Seed = 0x{seed:X})] on it."
            : "To repeat the failure, run it again with the saved example.");
        AppendComment(sb, "");
        foreach (var (parameter, value) in context.Method.GetParameters().Zip(context.Arguments))
        {
            AppendComment(sb, $"  {parameter.Name} = {ValueDisplay.Format(value).ReplaceLineEndings("\n  ")}");
        }

        if (context.Failure is { } failure)
        {
            AppendComment(sb, "");
            AppendComment(sb, $"{failure.GetType().FullName}: {failure.Message}");
        }
    }

    private static void AppendComment(StringBuilder sb, string text, string indent = "")
    {
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            sb.AppendLine($"{indent}// {line}".TrimEnd());
        }
    }
}
