// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Conjecture.Generators;

/// <summary>
/// Incremental source generator that writes the strategies for the types that tests use, into the project of the tests. So the types
/// themselves need no attribute, and can be in a project that doesn't know Conjecture.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class PlainTypeGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var parameters = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => PropertyStrategyRegistryGenerator.IsPropertyMethodCandidate(node),
                static (ctx, _) => FindParameterTypes(ctx))
            .SelectMany(static (types, _) => types)
            .Collect();

        var calls = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is GenericNameSyntax { Identifier.Text: "For", TypeArgumentList.Arguments.Count: 1 },
                static (ctx, cancellationToken) => FindCall(ctx, cancellationToken))
            .Where(static call => call.Type is not null)
            .Collect();

        var written = parameters.Combine(calls).Combine(context.CompilationProvider)
            .Select(static (item, cancellationToken) => Write(item.Left.Left, item.Left.Right!, item.Right, cancellationToken));

        // The text is mostly the same after a change in the editor, and then nothing after this step runs.
        context.RegisterSourceOutput(written.Select(static (result, _) => result.Source), static (ctx, source) =>
        {
            if (source.Length > 0)
            {
                ctx.AddSource("PlainTypeStrategies.g.cs", source);
            }
        });

        context.RegisterSourceOutput(written.SelectMany(static (result, _) => result.Diagnostics), static (ctx, diagnostic) => ctx.ReportDiagnostic(diagnostic));
    }

    private static ImmutableArray<(ITypeSymbol Type, Location Location)> FindParameterTypes(GeneratorSyntaxContext context)
    {
        return PropertyStrategyRegistryGenerator.TryGetPropertyMethodSymbol(context) is { } method
            ? [.. method.Parameters.Where(static p => !HasProviderAttribute(p)).Select(static p => (p.Type, p.Locations[0]))]
            : [];
    }

    private static bool HasProviderAttribute(IParameterSymbol parameter)
    {
        return SymbolHelpers.HasAttribute(parameter, "FromAttribute") || SymbolHelpers.HasAttribute(parameter, "FromMethodAttribute");
    }

    // Strategy.For<T>, called or passed as a method, also with `using static`.
    private static (ITypeSymbol? Type, Location Location) FindCall(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var name = (GenericNameSyntax)context.Node;
        SyntaxNode call = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name;
        var found = context.SemanticModel.GetSymbolInfo(call, cancellationToken);
        var isStrategy = (found.Symbol is null ? found.CandidateSymbols : [found.Symbol]).Any(static symbol =>
            symbol is IMethodSymbol { Name: "For", ContainingType: { Name: "Strategy", ContainingNamespace: { Name: "Conjecture", ContainingNamespace.IsGlobalNamespace: true } } });
        var location = (call.Parent is InvocationExpressionSyntax invocation ? invocation : call).GetLocation();
        return (isStrategy ? context.SemanticModel.GetTypeInfo(name.TypeArgumentList.Arguments[0], cancellationToken).Type : null, location);
    }

    private static (string Source, ImmutableArray<Diagnostic> Diagnostics) Write(
        ImmutableArray<(ITypeSymbol Type, Location Location)> parameters,
        ImmutableArray<(ITypeSymbol? Type, Location Location)> calls,
        Compilation compilation,
        CancellationToken cancellationToken)
    {
        if (compilation.GetTypeByMetadataName("Conjecture.DefaultStrategyAttribute") is null)
        {
            return ("", []);
        }

        PlainTypes types = new(compilation);
        List<(ITypeSymbol Type, Location Location)> named = [.. calls.Select(static call => (call.Type!, call.Location))];
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (attribute.AttributeClass is
                { Name: "GenerateStrategyAttribute", TypeArguments.Length: 1, ContainingNamespace: { Name: "Conjecture", ContainingNamespace.IsGlobalNamespace: true } } generic)
            {
                named.Add((generic.TypeArguments[0], attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation() ?? Location.None));
            }
        }

        var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
        foreach (var (provider, problem) in types.DefaultProblems)
        {
            diagnostics.Add(Diagnostic.Create(DiagnosticDescriptors.Con314, provider.Locations.FirstOrDefault(), provider.Name, problem));
        }

        PlainTypeEmitter emitter = new(types, compilation);
        HashSet<ITypeSymbol> visited = new(SymbolEqualityComparer.Default);

        // CON109 reports the parameters.
        foreach (var (type, location) in parameters)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (PlainTypes.IsKnown(type) && types.FindProblem(type) is null)
            {
                Add(type, location);
            }
        }

        foreach (var (type, location) in named)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!PlainTypes.IsKnown(type))
            {
                continue;
            }

            // Also with a default, which can call Strategy.For itself.
            if (types.FindProblem(type) is { } problem)
            {
                var rule = type.TypeKind == TypeKind.Interface ? DiagnosticDescriptors.Con310 : type.IsAbstract ? DiagnosticDescriptors.Con311 : DiagnosticDescriptors.Con312;
                diagnostics.Add(Diagnostic.Create(rule, location, Name(type), problem));
            }
            else
            {
                Add(type, location);
            }
        }

        return (emitter.Finish(), diagnostics.ToImmutable());

        void Add(ITypeSymbol type, Location location)
        {
            emitter.Add(type);
            foreach (var closed in types.FindIncompleteClosedTypes(type, visited))
            {
                var hidden = string.Join(", ", closed.Hidden.Select(static subtype => $"'{Name(subtype)}'"));
                diagnostics.Add(Diagnostic.Create(DiagnosticDescriptors.Con315, location, Name(closed.Symbol), hidden, types.HowToShow(closed.Symbol, closed.Hidden)));
            }
        }

        static string Name(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
    }
}