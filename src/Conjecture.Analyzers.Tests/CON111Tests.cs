// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON111Tests
{
    private const string Preamble = """
        using System;
        using Conjecture;
        [AttributeUsage(AttributeTargets.Method)] class PropertyTestAttribute : Attribute {}

        """;

    // --- Fires: Property.Maximize inside a non-[PropertyTest] method ---

    [Fact]
    public async Task Maximize_NonPropertyMethod_EmitsCon111()
    {
        await VerifyAsync(Preamble + """
            class Tests {
                public void Foo(double x) { {|CON111:Property.Maximize(x)|}; }
            }
            """);
    }

    // --- Fires: Property.Minimize inside a non-[PropertyTest] method ---

    [Fact]
    public async Task Minimize_NonPropertyMethod_EmitsCon111()
    {
        await VerifyAsync(Preamble + """
            class Tests {
                public void Foo(double x) { {|CON111:Property.Minimize(x)|}; }
            }
            """);
    }

    // --- Fires: Property.Maximize with no enclosing MethodDeclarationSyntax (static constructor) ---

    [Fact]
    public async Task Maximize_NoEnclosingMethod_EmitsCon111()
    {
        await VerifyAsync(Preamble + """
            class Tests {
                static Tests() { {|CON111:Property.Maximize(1.0)|}; }
            }
            """);
    }

    // --- Silent: Property.Maximize inside a [PropertyTest] method ---

    [Fact]
    public async Task Maximize_PropertyMethod_NoCon111()
    {
        await VerifyAsync(Preamble + """
            class Tests {
                [PropertyTest]
                public bool Foo(double x) { Property.Maximize(x); return x > 0; }
            }
            """);
    }

    // --- Silent: Property.Minimize inside a [PropertyTest] method ---

    [Fact]
    public async Task Minimize_PropertyMethod_NoCon111()
    {
        await VerifyAsync(Preamble + """
            class Tests {
                [PropertyTest]
                public bool Foo(double x) { Property.Minimize(x); return x < 0; }
            }
            """);
    }

    // --- Diagnostic severity is Warning ---

    [Fact]
    public async Task Maximize_NonPropertyMethod_Con111IsWarning()
    {
        await VerifyAsync(
            Preamble + """
            class Tests {
                public void Foo(double x) { {|#0:Property.Maximize(x)|}; }
            }
            """,
            new DiagnosticResult("CON111", DiagnosticSeverity.Warning).WithLocation(0));
    }

    // --- Diagnostic message contains the method name ---

    [Fact]
    public async Task Maximize_NonPropertyMethod_Con111MessageContainsMethodName()
    {
        await VerifyAsync(
            Preamble + """
            class Tests {
                public void Foo(double x) { {|#0:Property.Maximize(x)|}; }
            }
            """,
            new DiagnosticResult("CON111", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Maximize"));
    }

    [Fact]
    public async Task Minimize_NonPropertyMethod_Con111MessageContainsMethodName()
    {
        await VerifyAsync(
            Preamble + """
            class Tests {
                public void Foo(double x) { {|#0:Property.Minimize(x)|}; }
            }
            """,
            new DiagnosticResult("CON111", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("Minimize"));
    }

    // --- Silent: user-defined Property type (not Conjecture.Property) ---

    [Fact]
    public async Task UserDefinedProperty_Maximize_NonPropertyMethod_NoCon111()
    {
        await VerifyAsync("""
            using System;
            [AttributeUsage(AttributeTargets.Method)] class PropertyTestAttribute : Attribute {}
            static class Property { public static void Maximize(double x) { } }

            class Tests {
                public void Foo(double x) { Property.Maximize(x); }
            }
            """);
    }

    // --- Helpers ---

    private static Task VerifyAsync(string source, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON111Analyzer, DefaultVerifier> test = new()
        {
            TestCode = source,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        test.ExpectedDiagnostics.AddRange(expected);
        return test.RunAsync();
    }
}