// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON105Tests
{
    private const string Preamble = """
        using System;
        using Conjecture;
        [AttributeUsage(AttributeTargets.Method)] class PropertyTestAttribute : Attribute {}

        """;

    // --- [PropertyTest] param of type Person where Person has [GenerateStrategy] -> CON105 info ---

    [Fact]
    public async Task PropertyParam_TypeWithGenerateStrategy_EmitsCon105()
    {
        await VerifyAsync(Preamble + """
            [GenerateStrategy] class Person { }
            class Tests {
                [PropertyTest]
                public bool Foo({|CON105:Person p|}) => true;
            }
            """);
    }

    [Fact]
    public async Task PropertyParam_TypeWithGenerateStrategy_Con105IsInfo()
    {
        await VerifyAsync(
            Preamble + """
            [GenerateStrategy] class Person { }
            class Tests {
                [PropertyTest]
                public bool Foo({|#0:Person p|}) => true;
            }
            """,
            new DiagnosticResult("CON105", DiagnosticSeverity.Info).WithLocation(0));
    }

    // --- [PropertyTest] param with [From<PersonStrategyProvider>] -> no diagnostic ---

    [Fact]
    public async Task PropertyParam_WithFromAttribute_NoCon105()
    {
        await VerifyAsync(Preamble + """
            [GenerateStrategy] class Person { }
            class PersonStrategyProvider : IStrategyProvider { }
            class Tests {
                [PropertyTest]
                public bool Foo([From<PersonStrategyProvider>] Person p) => true;
            }
            """);
    }

    // --- Non-[PropertyTest] method -> no diagnostic ---

    [Fact]
    public async Task NonPropertyMethod_NoCon105()
    {
        await VerifyAsync(Preamble + """
            [GenerateStrategy] class Person { }
            class Tests {
                public bool Foo(Person p) => true;
            }
            """);
    }

    // --- Type without [GenerateStrategy] -> no diagnostic ---

    [Fact]
    public async Task PropertyParam_TypeWithoutGenerateStrategy_NoCon105()
    {
        await VerifyAsync(Preamble + """
            class Person { }
            class Tests {
                [PropertyTest]
                public bool Foo(Person p) => true;
            }
            """);
    }

    // --- Helpers ---

    private static Task VerifyAsync(string source, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON105Analyzer, DefaultVerifier> test = new()
        {
            TestCode = source,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        test.ExpectedDiagnostics.AddRange(expected);
        return test.RunAsync();
    }
}