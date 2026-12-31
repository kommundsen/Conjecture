// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Conjecture.DocsTests;

/// <summary>Compares code that describes the public API, such as <c>Strategy&lt;bool&gt; Strategy.Booleans()</c>, with the real one.</summary>
internal static partial class ApiDescription
{
    private static readonly SymbolDisplayFormat Format = SymbolDisplayFormat.MinimallyQualifiedFormat
        .WithMemberOptions(SymbolDisplayMemberOptions.IncludeType | SymbolDisplayMemberOptions.IncludeParameters)
        .WithGenericsOptions(SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeTypeConstraints)
        .WithParameterOptions(SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName
            | SymbolDisplayParameterOptions.IncludeDefaultValue | SymbolDisplayParameterOptions.IncludeParamsRefOut)
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private static readonly List<INamedTypeSymbol> Types =
        [.. SampleCompiler.Core.GlobalNamespace.GetNamespaceMembers().Single(x => x.Name == "Conjecture").GetTypeMembers().Where(IsPublic)];

    /// <summary>Returns the differences, or <see langword="null"/> when the code doesn't describe the API.</summary>
    public static IReadOnlyList<string>? FindDifferences(string path, int line, string code)
    {
        var starts = SignatureStart().Matches(code).Select(x => x.Index).ToList();
        return starts.Count > 0
            ? [.. starts.Zip([.. starts.Skip(1), code.Length]).SelectMany(x => CompareMethod(code[x.First..x.Second], $"{path}({GetLine(x.First)})"))]
            : CompareTypes();

        int GetLine(int position)
        {
            return line + code[..position].Count(x => x == '\n');
        }

        IReadOnlyList<string>? CompareTypes()
        {
            var types = CSharpSyntaxTree.ParseText(code).GetCompilationUnitRoot().Members;
            return types.Count > 0 && types.All(x => FindType(x) is not null)
                ? [.. types.SelectMany(x => CompareType((BaseTypeDeclarationSyntax)x, FindType(x)!, $"{path}({GetLine(x.SpanStart)})"))]
                : null;
        }
    }

    private static INamedTypeSymbol? FindType(MemberDeclarationSyntax member)
    {
        return member is BaseTypeDeclarationSyntax type ? Types.Find(x => x.Name == type.Identifier.Text) : null;
    }

    private static IEnumerable<string> CompareMethod(string code, string place)
    {
        if (SyntaxFactory.ParseMemberDeclaration(Comment().Replace(code, "").Trim().TrimEnd(';') + ";") is not MethodDeclarationSyntax method || method.ContainsDiagnostics)
        {
            return [$"{place}: this isn't a complete signature: {code.Trim()}"];
        }

        var type = method.ExplicitInterfaceSpecifier?.Name.ToString();
        var methods = Types.Where(x => type is null || x.Name == type)
            .SelectMany(x => x.GetMembers(method.Identifier.Text))
            .OfType<IMethodSymbol>()
            .Where(IsPublic)
            .ToList();
        var described = method.WithModifiers(default).WithExplicitInterfaceSpecifier(null).ToString().TrimEnd(';');
        return Explain(described, methods.Select(x => x.ToDisplayString(Format)).Concat(methods.Where(x => x.IsExtensionMethod).SelectMany(WithoutReceiver)), place);
    }

    /// <summary>The docs can leave out the parameter that an extension method extends.</summary>
    private static IEnumerable<string> WithoutReceiver(IMethodSymbol method)
    {
        var parameters = string.Join(", ", method.Parameters.Select(x => x.ToDisplayString(Format)));
        var others = string.Join(", ", method.Parameters.Skip(1).Select(x => x.ToDisplayString(Format)));
        var text = method.ToDisplayString(Format);
        return [text.Replace($"({parameters})", $"(this {parameters})"), text.Replace($"({parameters})", $"({others})")];
    }

    private static IEnumerable<string> CompareType(BaseTypeDeclarationSyntax described, INamedTypeSymbol type, string place)
    {
        var members = type.GetMembers().Where(IsPublic).ToList();
        if (described is EnumDeclarationSyntax values)
        {
            var names = string.Join(", ", values.Members.Select(x => x.Identifier.Text));
            return Explain(names, [string.Join(", ", members.OfType<IFieldSymbol>().Select(x => x.Name))], place);
        }

        var constructors = members.OfType<IMethodSymbol>().Where(x => x.MethodKind == MethodKind.Constructor).Select(x => x.ToDisplayString(Format)).ToList();
        var properties = members.OfType<IPropertySymbol>().Select(Describe).ToList();
        return described.DescendantNodesAndSelf().SelectMany(node => node switch
        {
            TypeDeclarationSyntax { ParameterList: { } parameters } => Explain($"{type.Name}{parameters}", constructors, place),
            ConstructorDeclarationSyntax x => Explain($"{type.Name}{x.ParameterList}", constructors, place),
            PropertyDeclarationSyntax x => Explain($"{x.Type} {x.Identifier} {x.AccessorList}", properties, place),
            _ => [],
        });
    }

    private static string Describe(IPropertySymbol property)
    {
        var setter = property.SetMethod is { DeclaredAccessibility: Accessibility.Public } method ? (method.IsInitOnly ? " init;" : " set;") : "";
        return $"{property.ToDisplayString(Format)} {{ get;{setter} }}";
    }

    private static IEnumerable<string> Explain(string described, IEnumerable<string> real, string place)
    {
        var choices = real.ToList();
        return choices.Any(x => Normalize(x) == Normalize(described))
            ? []
            : [$"{place}: the API has no {described}, but it has:{string.Concat(choices.DefaultIfEmpty("nothing with this name").Select(x => $"\n    {x}"))}"];
    }

    private static string Normalize(string code)
    {
        // The API has `kind = Both` where C# needs `kind = IPAddressKind.Both`.
        return EnumName().Replace(WhiteSpace().Replace(code, ""), "=").Replace("default(CancellationToken)", "default");
    }

    private static bool IsPublic(ISymbol symbol)
    {
        return symbol.DeclaredAccessibility == Accessibility.Public;
    }

    // Without a `=` or a body.
    [GeneratedRegex(@"^(public (static )?)?(Strategy<[^=\n]*>|ForConfiguration<\w+>|Task(<[^=\n]*>)?) (\w+\.)?\w+(<[\w, ]+>)?\((?![^;]*(\{|=>))", RegexOptions.Multiline)]
    private static partial Regex SignatureStart();

    [GeneratedRegex("//.*")]
    private static partial Regex Comment();

    [GeneratedRegex(@"=[A-Za-z]\w*\.")]
    private static partial Regex EnumName();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}