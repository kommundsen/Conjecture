// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Reflection;

using Conjecture.Internal;

using Microsoft.Extensions.Logging.Abstractions;

using Xunit;

namespace Conjecture.Playground;

/// <summary>Runs the methods with <c>[PropertyTest]</c> or <c>[Fact]</c> in a compiled assembly.</summary>
internal static class PropertyRunner
{
    private const int MaxOutputLength = 10_000;
    private const int MaxFailingExamples = 1_000;

    internal static List<MethodInfo> Find(Assembly assembly)
    {
        return
        [
            .. assembly.GetTypes()
                .Where(type => !type.IsAbstract || type.IsSealed)
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                .Where(method => method.IsDefined(typeof(PropertyTestAttribute)) || method.IsDefined(typeof(FactAttribute))),
        ];
    }

    internal static async Task<PropertyResult> Run(MethodInfo method)
    {
        var started = Stopwatch.GetTimestamp();
        List<string> failing = [];
        FailingExample? smallestExample = null;
        using StringWriter output = new();
        var console = Console.Out;
        Console.SetOut(output);
        try
        {
            var parameters = method.GetParameters();
            var instance = method.IsStatic ? null : Activator.CreateInstance(method.DeclaringType!);
            if (method.GetCustomAttribute<PropertyTestAttribute>() is not { } attribute)
            {
                await TestCaseHelper.InvokeAsync(method, instance, []);
                return Finish(true, 1, null);
            }

            var examples = AttributeValue.GetExamples(method);
            foreach (var arguments in examples)
            {
                try
                {
                    using var scope = CurrentExample.StartExplicit();
                    await TestCaseHelper.InvokeAsync(method, instance, arguments);
                }
                catch (Exception ex) when (ex is not UnsatisfiedAssumptionException)
                {
                    smallestExample = new(
                        [.. parameters.Zip(arguments, (parameter, value) => new FailingValue(parameter.Name!, ValueDisplay.Format(value), null))],
                        null,
                        ex.Message,
                        null);
                    return Finish(false, 0, TestCaseHelper.BuildExampleFailureMessage(arguments, parameters, ex));
                }
            }

            var settings = SettingsResolver.Resolve(method, attribute.Overrides, NullLogger.Instance) with
            {
                // The page shows how one failure shrinks.
                ReportMultipleBugs = false,
            };
            var result = await TestRunner.RunAsync(settings, async data =>
            {
                try
                {
                    var arguments = SharedParameterStrategyResolver.Resolve(parameters, data);
                    await TestCaseHelper.InvokeAsync(method, instance, arguments);
                }
                catch (Exception ex) when (ex is not UnsatisfiedAssumptionException && data.Status != Status.Overrun)
                {
                    var example = Describe(parameters, data.IRNodes);
                    if (failing.Count < MaxFailingExamples && (failing.Count == 0 || failing[^1] != example))
                    {
                        failing.Add(example);
                    }

                    throw;
                }
            });
            if (!result.Passed)
            {
                // After shrinking, Conjecture tries other values to explain the failure. Those aren't shrink steps.
                var smallest = Describe(parameters, result.Counterexample!);
                smallestExample = new(
                    [.. TestCaseHelper.Replay(result.Counterexample!, parameters).Select((pair, i) =>
                        new FailingValue(pair.Name, ValueDisplay.Format(pair.Value), result.Explanation?.Remarks.GetValueOrDefault(i)))],
                    result.Explanation?.Summary,
                    result.Failure!.Message,
                    result.ExampleCount);
                var last = failing.IndexOf(smallest);
                if (last >= 0)
                {
                    failing.RemoveRange(last + 1, failing.Count - last - 1);
                }
                else
                {
                    failing.Add(smallest);
                }
            }

            var message = result.Passed ? null : TestCaseHelper.BuildFailureMessage(result, parameters, withStackTrace: false);
            return Finish(result.Passed, result.ExampleCount + examples.Count, message);
        }
        catch (PropertyFailedException ex)
        {
            // Test frameworks show the inner exception below the message.
            var failure = ex.InnerException is { } inner ? $"{Environment.NewLine}{inner.GetType().FullName}: {inner.Message}" : "";
            return Finish(false, 0, ex.Message + failure);
        }
        catch (Exception ex)
        {
            return Finish(false, 0, $"{ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            Console.SetOut(console);
        }

        PropertyResult Finish(bool passed, long exampleCount, string? message)
        {
            var text = output.ToString();
            return new(
                method.Name,
                passed,
                exampleCount,
                failing,
                smallestExample,
                message,
                text.Length > MaxOutputLength ? text[..MaxOutputLength] + "…" : text,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    // Generates the values again, because the property can change its arguments, and a state machine can fail without any.
    private static string Describe(ParameterInfo[] parameters, IReadOnlyList<IRNode> nodes)
    {
        return string.Join(", ", TestCaseHelper.Replay(nodes, parameters).Select(static pair => $"{pair.Name} = {ValueDisplay.Format(pair.Value)}"));
    }
}