// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON109Tests
{
    // Stub types so tests don't need external assembly references.
    // IStrategyProvider and From<T> are stubbed; [GenerateStrategy] is imported from Conjecture.Core.
    private const string Preamble = """
        using System;
        using Conjecture;
        [AttributeUsage(AttributeTargets.Method)] class PropertyTestAttribute : Attribute {}

        """;

    // --- [PropertyTest] parameter of custom type with no strategy → CON109 ---

    [Theory]
    [InlineData(
        "class Widget { Widget() { } }",
        "Widget {|CON109:w|}")]
    [InlineData(
        "interface IShape { }",
        "IShape {|CON109:s|}")]
    [InlineData(
        "class Person { public Person(TimeProvider clock) { } }",
        "System.Collections.Generic.List<Person> {|CON109:p|}")]
    [InlineData(
        "",
        "TimeProvider {|CON109:clock|}")]
    [InlineData(
        "",
        "System.Collections.Generic.List<TimeProvider> {|CON109:clocks|}")]
    [InlineData(
        "",
        "System.Collections.Generic.SortedSet<Index> {|CON109:indices|}")]
    [InlineData(
        "",
        "object {|CON109:o|}")]
    public async Task PropertyParam_CustomType_EmitsCon109(string typeDecl, string param)
    {
        await VerifyAsync(Preamble + $$"""
            {{typeDecl}}
            class Tests {
                [PropertyTest]
                public bool Foo({{param}}) => true;
            }
            """);
    }

    // --- Strategies resolved via [From<T>] or [GenerateStrategy] → no diagnostic ---

    [Fact]
    public async Task PropertyParam_WithFromAttribute_NoCon109()
    {
        await VerifyAsync(Preamble + """
            struct MyPoint { public int X; public int Y; }
            class MyPointStrategy : IStrategyProvider { }
            class Tests {
                [PropertyTest]
                public bool Foo([From<MyPointStrategy>] MyPoint p) => true;
            }
            """);
    }

    [Fact]
    public async Task PropertyParam_TypeWithGenerateStrategyAttribute_NoCon109()
    {
        await VerifyAsync(Preamble + """
            [GenerateStrategy] class Person { }
            class Tests {
                [PropertyTest]
                public bool Foo(Person p) => true;
            }
            """);
    }

    // --- Built-in / known types → no diagnostic ---

    [Theory]
    [InlineData("int x", "x >= 0")]
    [InlineData("bool b", "b || !b")]
    [InlineData("string s", "s is not null")]
    [InlineData("double d", "double.IsFinite(d) || !double.IsFinite(d)")]
    [InlineData("System.Int32 x", "x >= 0")]
    [InlineData("int[] xs", "true")]
    [InlineData("decimal? m", "true")]
    [InlineData("System.Guid id", "true")]
    [InlineData("DayOfWeek day", "true")]
    [InlineData("System.Collections.Generic.List<int> xs", "true")]
    [InlineData("System.Collections.Generic.IReadOnlyDictionary<string, (int, Guid)[]> map", "true")]
    [InlineData("System.Collections.Generic.Queue<int> queue", "true")]
    [InlineData("System.Collections.Generic.SortedSet<Version> versions", "true")]
    [InlineData("ReadOnlyMemory<byte> bytes", "true")]
    public async Task PropertyParam_BuiltInType_NoCon109(string param, string body)
    {
        await VerifyAsync(Preamble + $$"""
            class Tests {
                [PropertyTest]
                public bool Foo({{param}}) => {{body}};
            }
            """);
    }

    [Theory]
    [InlineData("struct MyPoint { public int X; public int Y; }", "MyPoint")]
    [InlineData("class Widget { }", "Widget")]
    [InlineData("class Person { public string Name { get; set; } public Person Friend { get; } }", "System.Collections.Generic.Dictionary<int, Person>")]
    [InlineData("abstract class Shape { } class Circle : Shape { }", "Shape")]
    public async Task PropertyParam_PlainType_NoCon109(string typeDecl, string type)
    {
        await VerifyAsync(Preamble + $$"""
            {{typeDecl}}
            class Tests {
                [PropertyTest]
                public bool Foo({{type}} value) => true;
            }
            """);
    }

    [Fact]
    public async Task PropertyParam_TypeWithDefaultStrategy_NoCon109()
    {
        await VerifyAsync(Preamble + """
            [DefaultStrategy] class Clocks : IStrategyProvider<TimeProvider> { public Strategy<TimeProvider> Create() => null; }
            class Tests {
                [PropertyTest]
                public bool Foo(TimeProvider[] clocks) => true;
            }
            """);
    }

    [Fact]
    public async Task PropertyParam_WithFromMethod_NoCon109()
    {
        await VerifyAsync(Preamble + """
            struct MyPoint { }
            class Tests {
                static Strategy<MyPoint> Points() => Strategy.Constant(new MyPoint());
                [PropertyTest]
                public bool Foo([FromMethod("Points")] MyPoint p) => true;
            }
            """);
    }

    [Fact]
    public async Task PropertyParam_ListOfTypeWithProvider_NoCon109()
    {
        await VerifyAsync(Preamble + """
            struct MyPoint { }
            [GenerateStrategy] class MyPointStrategyProvider : IStrategyProvider<MyPoint>
            {
                public Strategy<MyPoint> Create() => Strategy.Constant(new MyPoint());
            }
            class Tests {
                [PropertyTest]
                public bool Foo(System.Collections.Generic.List<MyPoint> p) => true;
            }
            """);
    }

    // --- Methods without [PropertyTest] → no diagnostic ---

    [Fact]
    public async Task NonPropertyMethod_CustomStructParam_NoCon109()
    {
        await VerifyAsync(Preamble + """
            struct MyPoint { public int X; public int Y; }
            class Tests {
                public bool Foo(MyPoint p) => true;
            }
            """);
    }

    // --- Diagnostic span and metadata ---

    [Fact]
    public async Task PropertyParam_CustomStruct_Con109IsWarning()
    {
        await VerifyAsync(
            Preamble + """
            class MyPoint { public MyPoint(TimeProvider clock) { } }
            class Tests {
                [PropertyTest]
                public bool Foo(MyPoint {|#0:p|}) => true;
            }
            """,
            new DiagnosticResult("CON109", DiagnosticSeverity.Warning).WithLocation(0));
    }

    [Fact]
    public async Task PropertyParam_CustomStruct_Con109MessageContainsParamAndType()
    {
        await VerifyAsync(
            Preamble + """
            class MyPoint { public MyPoint(TimeProvider clock) { } }
            class Tests {
                [PropertyTest]
                public bool Foo(MyPoint {|#0:p|}) => true;
            }
            """,
            new DiagnosticResult("CON109", DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("p", "MyPoint", "'MyPoint.clock' is 'System.TimeProvider', which is a .NET type without a strategy"));
    }

    // --- Helpers ---

    private static Task VerifyAsync(string source, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON109Analyzer, DefaultVerifier> test = new()
        {
            TestCode = source,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        test.ExpectedDiagnostics.AddRange(expected);
        return test.RunAsync();
    }
}