// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.Loader;
using System.Text.RegularExpressions;

using Conjecture.Internal;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using Xunit;

namespace Conjecture.SelfTests;

/// <summary>Compiles the C# that Conjecture writes for its examples, and compares the values.</summary>
public class LiteralSelfTests
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(static path => MetadataReference.CreateFromFile(path)),
    ];

    [PropertyTest(MaxExamples = 50)]
    public void CSharpLiteral_CompiledAgain_GivesAnEqualValue([From<TypedValues>] List<TypedValue> values)
    {
        CSharpLiteral literal = new();
        var expressions = values.ConvertAll(value => (Type: literal.Name(value.Type), Text: literal.Of(value.Value, value.Type)));
        Assert.DoesNotContain(expressions, static expression => expression.Text is null);

        var results = Evaluate(expressions!, literal.Usings);

        Assert.All(values.Zip(results), static pair =>
        {
            Assert.Null(ValueDifference.Find(pair.First.Value, pair.Second));
            Assert.Equal(ValueDisplay.Format(pair.First.Value), ValueDisplay.Format(pair.Second));
            Assert.Equal(pair.First.Value?.GetType(), pair.Second?.GetType());
        });
    }

    [PropertyTest(MaxExamples = 50)]
    public void Quote_CompiledAgain_GivesTheSameText([From<Texts>] List<string> texts)
    {
        var results = Evaluate(texts.ConvertAll(static text => ("string", TextEscaper.Quote(text))), []);

        Assert.Equal(texts, results);
    }

    private static List<object?> Evaluate(List<(string Type, string Text)> expressions, IEnumerable<string> namespaces)
    {
        var code = $$"""
            #nullable enable
            {{string.Join("\n", namespaces.Select(static name => $"using {name};"))}}
            public static class Values
            {
            {{string.Join("\n", expressions.Select(static (expression, i) => $"public static {expression.Type} Value{i}() => {expression.Text};"))}}
            }
            """;
        var compilation = CSharpCompilation.Create(
            "Values", [CSharpSyntaxTree.ParseText(code)], References, new(OutputKind.DynamicallyLinkedLibrary));
        using MemoryStream stream = new();
        var emitted = compilation.Emit(stream);
        Assert.True(emitted.Success, string.Join("\n", emitted.Diagnostics) + "\n" + code);

        stream.Position = 0;
        AssemblyLoadContext context = new("Values", isCollectible: true);
        try
        {
            var type = context.LoadFromStream(stream).GetType("Values")!;
            return [.. expressions.Select((_, i) => type.GetMethod($"Value{i}")!.Invoke(null, null))];
        }
        finally
        {
            context.Unload();
        }
    }

    public sealed record TypedValue(Type Type, object? Value);

    public sealed record Event(string Name, DateTimeOffset Time, byte Level, short? Room);

    private sealed class TypedValues : IStrategyProvider<List<TypedValue>>
    {
        public Strategy<List<TypedValue>> Create()
        {
            return Strategy.Lists(
                Strategy.OneOf(
                    Of(Strategy.For<int>()), Of(Strategy.For<long>()), Of(Strategy.For<ulong>()), Of(Strategy.For<uint>()),
                    Of(Strategy.For<byte>()), Of(Strategy.For<sbyte>()), Of(Strategy.For<short>()), Of(Strategy.For<ushort>()),
                    Of(Strategy.Doubles()), Of(Strategy.Floats()), Of(Strategy.Decimals()), Of(Strategy.For<BigInteger>()),
                    Of(Strategy.Chars()), Of(Strategy.Strings()), Of(Strategy.Strings(0, 20, 0, 0x10FFFF)),
                    Of(Strategy.DateTimes()), Of(Strategy.DateTimeOffsets()), Of(Strategy.TimeSpans()), Of(Strategy.DateOnlys()),
                    Of(Strategy.TimeOnlys()), Of(Strategy.Guids()), Of(Strategy.Versions()), Of(Strategy.Uris()),
                    Of(Strategy.Enums<RegexOptions>()), Of(Strategy.For<int?>()), Of(Strategy.For<short?>()),
                    Of(Strategy.For<(int, string, double?)>()), Of(Strategy.For<List<string>>()), Of(Strategy.For<byte[]>()),
                    Of(Strategy.For<HashSet<long>>()), Of(Strategy.For<Dictionary<string, List<int>>>()), Of(Strategy.For<ImmutableArray<char>>()),
                    Of(Strategy.For<Stack<int>>()), Of(Strategy.For<Queue<string>>()), Of(Events()), Of(Strategy.Arrays(Events())),
                    Of(Objects()), Of(Strategy.Lists(Objects())), Of(Strategy.Tuples(Objects(), Strategy.For<byte>()))),
                1, 20);
        }

        private static Strategy<TypedValue> Of<T>(Strategy<T> values)
        {
            return values.Select(static value => new TypedValue(typeof(T), value));
        }

        private static Strategy<Event> Events()
        {
            return Strategy.Compose(static c => new Event(
                c.Generate(Strategy.Strings()), c.Generate(Strategy.DateTimeOffsets()), c.Generate(Strategy.For<byte>()), c.Generate(Strategy.For<short?>())));
        }

        /// <summary>Where the type of the place doesn't tell the type of the value.</summary>
        private static Strategy<object> Objects()
        {
            return Strategy.OneOf(
                Boxed<int>(), Boxed<byte>(), Boxed<sbyte>(), Boxed<short>(), Boxed<ushort>(), Boxed<uint>(), Boxed<long>(), Boxed<char>());
        }

        private static Strategy<object> Boxed<T>()
        {
            return Strategy.For<T>().Select(static value => (object)value!);
        }
    }

    private sealed class Texts : IStrategyProvider<List<string>>
    {
        public Strategy<List<string>> Create()
        {
            var longTexts = Strategy.Tuples(Strategy.Strings("ab\"\0", 0, 3), Strategy.Integers(45, 60), Strategy.Strings("ab\"1", 0, 3))
                .Select(static x => x.Item1 + new string('a', x.Item2) + x.Item3);
            return Strategy.Lists(
                Strategy.OneOf(Strategy.Strings(0, 20, 0, 0x10FFFF), Strategy.Strings("a\00\u0301\"\\é1", 0, 12), longTexts), 1, 50);
        }
    }
}