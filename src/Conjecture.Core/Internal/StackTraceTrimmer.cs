// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

internal static class StackTraceTrimmer
{
    private static readonly string[] FilteredPrefixes =
    [
        "--- End of stack trace from previous location",
        "Conjecture.Internal.",
        "Conjecture.PropertyTestAttribute.",
        "Conjecture.Property.",
        "Conjecture.StateMachineStrategy`",
        "Conjecture.Strategy`",
        "InvokeStub_",
        "NUnit.Framework.",
        "System.Runtime.CompilerServices.AsyncMethodBuilderCore.",
        "System.Runtime.CompilerServices.AsyncTaskMethodBuilder`",
        "System.RuntimeMethodHandle.",
        "System.Reflection.MethodBase.",
        "System.Reflection.MethodBaseInvoker.",
        "System.Reflection.MethodInvoker.",
        "System.Reflection.RuntimeMethodInfo.",
        "Microsoft.VisualStudio.TestPlatform.MSTest.",
    ];

    internal static string Trim(string? stackTrace)
    {
        if (string.IsNullOrEmpty(stackTrace))
        {
            return string.Empty;
        }

        var lines = stackTrace.Split(Environment.NewLine);
        List<string> kept = [];
        foreach (var line in lines)
        {
            var trimmed = line.TrimStart();
            if (!IsFiltered(trimmed.StartsWith("at ", StringComparison.Ordinal) ? trimmed[3..] : trimmed))
            {
                kept.Add(line);
            }
        }

        return string.Join(Environment.NewLine, kept);
    }

    private static bool IsFiltered(string qualifiedMethod)
    {
        foreach (var prefix in FilteredPrefixes)
        {
            if (qualifiedMethod.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}