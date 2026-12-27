// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Reflection;

using Conjecture.Internal;

using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture.Playground;

/// <summary>Runs the methods with <c>[PropertyTest]</c> in a compiled assembly.</summary>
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
                .Where(method => method.IsDefined(typeof(PropertyTestAttribute))),
        ];
    }

    internal static async Task<PropertyResult> Run(MethodInfo method)
    {
        var started = Stopwatch.GetTimestamp();
        List<string> failing = [];
        using StringWriter output = new();
        var console = Console.Out;
        Console.SetOut(output);
        try
        {
            var parameters = method.GetParameters();
            var instance = method.IsStatic ? null : Activator.CreateInstance(method.DeclaringType!);
            var overrides = method.GetCustomAttribute<PropertyTestAttribute>()!.Overrides;
            var settings = SettingsResolver.Resolve(method, overrides, NullLogger.Instance);
            var result = await TestRunner.RunAsync(settings, async data =>
            {
                var arguments = SharedParameterStrategyResolver.Resolve(parameters, data);

                // Before the call, because the property can change its arguments.
                var example = Describe(parameters, arguments);
                try
                {
                    await TestCaseHelper.InvokeAsync(method, instance, arguments);
                }
                catch (Exception ex) when (ex is not UnsatisfiedAssumptionException)
                {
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
                var smallest = Describe(parameters, SharedParameterStrategyResolver.Resolve(parameters, ConjectureData.ForRecord(result.Counterexample!)));
                var last = failing.IndexOf(smallest);
                if (last >= 0)
                {
                    failing.RemoveRange(last + 1, failing.Count - last - 1);
                }
            }

            var message = result.Passed ? null : TestCaseHelper.BuildFailureMessage(result, parameters, withStackTrace: false);
            return Finish(result.Passed, result.ExampleCount, message);
        }
        catch (Exception ex)
        {
            return Finish(false, 0, $"{ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            Console.SetOut(console);
        }

        PropertyResult Finish(bool passed, int exampleCount, string? message)
        {
            var text = output.ToString();
            return new(
                method.Name,
                passed,
                exampleCount,
                failing,
                message,
                text.Length > MaxOutputLength ? text[..MaxOutputLength] + "…" : text,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }

    private static string Describe(ParameterInfo[] parameters, object[] arguments)
    {
        return string.Join(", ", parameters.Zip(arguments, (parameter, value) => $"{parameter.Name} = {ValueDisplay.Format(value)}"));
    }
}
