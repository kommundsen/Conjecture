// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Text.RegularExpressions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Conjecture.DocsTests;

/// <summary>
/// Code that has to compile together: a code block, or a part of one. A block with "wrong" and "better" versions of the
/// same thing has a part for each. The code can be types, methods without a class, statements, or a mix.
/// </summary>
internal sealed partial class Sample
{
    private const string PlaceholderCode = "throw null!";

    private static readonly CSharpParseOptions ScriptOptions = new(LanguageVersion.Latest, kind: SourceCodeKind.Script);

    private readonly HashSet<string> usedNames;
    private readonly HashSet<string> knownNames;

    private Sample(string path, int line, TestFramework? framework, CompilationUnitSyntax header, IReadOnlyList<MemberDeclarationSyntax> members)
    {
        Path = path;
        Line = line;
        Framework = framework;
        Members = members;
        Usings = [.. header.Usings.Select(x => WithLine(x))];
        AssemblyAttributes = [.. header.AttributeLists.Select(x => WithLine(x))];
        usedNames = [.. members.Concat<SyntaxNode>(header.AttributeLists).SelectMany(FindUsedNames)];
        knownNames = [.. members.SelectMany(FindDeclaredNames)];
    }

    public string Path { get; }

    /// <summary>The line of the file where the code block starts, counted from 1.</summary>
    public int Line { get; }

    public TestFramework? Framework { get; }

    public IReadOnlyList<MemberDeclarationSyntax> Members { get; }

    public IReadOnlyList<string> Usings { get; }

    public IReadOnlyList<string> AssemblyAttributes { get; }

    /// <summary>Splits code into samples, and adds the errors in its syntax.</summary>
    public static IReadOnlyList<Sample> Parse(string path, int line, TestFramework? framework, string code, ICollection<string> errors)
    {
        // `...` stands for code that the reader doesn't need to see, and `#:` lines are for the SDK.
        var text = SdkDirective().Replace(Placeholder().Replace(code, match => match.Groups["end"].Value == "}" ? $"{PlaceholderCode};" : PlaceholderCode), "");
        var tree = CSharpSyntaxTree.ParseText(text, NotScript().IsMatch(text) ? CSharpParseOptions.Default : ScriptOptions);
        foreach (var error in tree.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error))
        {
            errors.Add($"{path}({line + error.Location.GetLineSpan().StartLinePosition.Line}): {error.Id}: {error.GetMessage()}");
        }

        var root = tree.GetCompilationUnitRoot();
        List<Sample> samples = [];
        List<MemberDeclarationSyntax> members = [];
        HashSet<string> keys = [];
        foreach (var member in root.Members)
        {
            var key = GetKey(member);
            if (members.Count > 0 && (keys.Contains(key) || OtherVersion().IsMatch(member.GetLeadingTrivia().ToFullString())))
            {
                samples.Add(new(path, line, framework, root, members));
                members = [];
                keys = [];
            }

            members.Add(member);
            keys.Add(key);
        }

        if (members.Count > 0 || root.AttributeLists.Count > 0 || root.Usings.Count > 0)
        {
            samples.Add(new(path, line, framework, root, members));
        }

        return samples;
    }

    /// <summary>Finds what the sample needs from other samples, most relevant first.</summary>
    public IReadOnlyList<(Sample Source, MemberDeclarationSyntax Member)> FindMissing(IReadOnlyList<Sample> others)
    {
        List<(Sample Source, MemberDeclarationSyntax Member)> found = [];
        HashSet<string> known = [.. knownNames];
        Queue<string> names = new(usedNames);
        AddUsed();

        // A generated strategy for an abstract type needs at least one of its subtypes.
        var all = Members.Concat(found.Select(x => x.Member)).ToList();
        foreach (var name in all.Where(x => x.Modifiers.Any(SyntaxKind.AbstractKeyword)).SelectMany(GetNames))
        {
            if (!all.Any(x => IsSubtype(x, name)))
            {
                AddFirst(x => IsSubtype(x, name) && !GetNames(x).Any(known.Contains));
            }
        }

        AddUsed();
        return found;

        void AddUsed()
        {
            while (names.TryDequeue(out var name))
            {
                if (!known.Contains(name))
                {
                    AddFirst(x => GetNames(x).Contains(name));
                }
            }
        }

        void AddFirst(Func<MemberDeclarationSyntax, bool> isWanted)
        {
            if (others.FirstOrDefault(x => x.Members.Any(isWanted)) is not { } source)
            {
                return;
            }

            foreach (var member in source.Members.Where(isWanted).ToList())
            {
                known.UnionWith(GetNames(member));
                found.Add((source, member));
                foreach (var name in FindUsedNames(member).Except(FindDeclaredNames(member)))
                {
                    names.Enqueue(name);
                }
            }
        }
    }

    /// <summary>The <c>CON</c> rules that comments in the code mention, with the line if the comment is behind code.</summary>
    public IEnumerable<(string Rule, int? Line)> FindMentionedRules()
    {
        foreach (var comment in Members.SelectMany(x => x.DescendantTrivia()).Where(x => x.IsKind(SyntaxKind.SingleLineCommentTrivia)))
        {
            var text = comment.SyntaxTree!.GetText();
            var line = text.Lines.GetLineFromPosition(comment.SpanStart);
            var isBehindCode = !string.IsNullOrWhiteSpace(text.ToString(new(line.Start, comment.SpanStart - line.Start)));
            foreach (Match match in Rule().Matches(comment.ToString()))
            {
                yield return (match.Value, isBehindCode ? Line + line.LineNumber : null);
            }
        }
    }

    /// <summary>The code of a node, with a directive that lets the compiler report the lines of the page.</summary>
    public string WithLine(SyntaxNode node)
    {
        var line = node.SyntaxTree.GetLineSpan(node.FullSpan).StartLinePosition.Line;
        return $"#line {Line + line} \"{Path}\"\n{node.ToFullString()}\n#line default\n";
    }

    public static bool IsType(MemberDeclarationSyntax member)
    {
        return member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax or BaseNamespaceDeclarationSyntax;
    }

    /// <summary>A script takes a local variable for a field, but only a field has modifiers.</summary>
    public static bool IsStatement(MemberDeclarationSyntax member)
    {
        return member is GlobalStatementSyntax or FieldDeclarationSyntax { Modifiers.Count: 0 };
    }

    private static IEnumerable<string> GetNames(MemberDeclarationSyntax member)
    {
        return member switch
        {
            BaseNamespaceDeclarationSyntax x => x.Members.SelectMany(GetNames),
            BaseTypeDeclarationSyntax x => [x.Identifier.Text],
            DelegateDeclarationSyntax x => [x.Identifier.Text],
            MethodDeclarationSyntax x => [x.Identifier.Text],
            PropertyDeclarationSyntax x => [x.Identifier.Text],
            FieldDeclarationSyntax x => x.Declaration.Variables.Select(variable => variable.Identifier.Text),
            GlobalStatementSyntax { Statement: LocalDeclarationStatementSyntax x } => x.Declaration.Variables.Select(variable => variable.Identifier.Text),
            _ => [],
        };
    }

    private static bool IsSubtype(MemberDeclarationSyntax member, string name)
    {
        return member is BaseTypeDeclarationSyntax { BaseList.Types: var types } && types.Any(x => x.Type.ToString() == name);
    }

    private static string GetKey(MemberDeclarationSyntax member)
    {
        return member is MethodDeclarationSyntax method
            ? $"{method.Identifier.Text}({string.Join(',', method.ParameterList.Parameters.Select(x => x.Type))})"
            : string.Join(',', GetNames(member).DefaultIfEmpty($"{member.SpanStart}"));
    }

    private static IEnumerable<string> FindUsedNames(SyntaxNode node)
    {
        return node.DescendantNodes()
            .OfType<SimpleNameSyntax>()
            .Where(x => !(x.Parent is MemberAccessExpressionSyntax access && access.Name == x) && x.Parent is not (NameColonSyntax or MemberBindingExpressionSyntax))
            .SelectMany(x => x.Ancestors().Any(ancestor => ancestor is AttributeSyntax attribute && attribute.Name.Span.Contains(x.Span))
                ? [x.Identifier.Text, $"{x.Identifier.Text}Attribute"]
                : new[] { x.Identifier.Text });
    }

    private static IEnumerable<string> FindDeclaredNames(SyntaxNode node)
    {
        return node.DescendantNodesAndSelf()
            .Select(x => x switch
            {
                BaseTypeDeclarationSyntax y => y.Identifier,
                DelegateDeclarationSyntax y => y.Identifier,
                MethodDeclarationSyntax y => y.Identifier,
                PropertyDeclarationSyntax { Parent: CompilationUnitSyntax } y => y.Identifier,
                VariableDeclaratorSyntax y => y.Identifier,
                // `record Order(Customer Customer)` still needs the type.
                ParameterSyntax y when y.Parent?.Parent is not TypeDeclarationSyntax => y.Identifier,
                TypeParameterSyntax y => y.Identifier,
                SingleVariableDesignationSyntax y => y.Identifier,
                ForEachStatementSyntax y => y.Identifier,
                FromClauseSyntax y => y.Identifier,
                LetClauseSyntax y => y.Identifier,
                _ => default,
            })
            .Select(x => x.Text)
            .Where(x => !string.IsNullOrEmpty(x));
    }

    [GeneratedRegex(@"(?<=(=>|\{)\s*)\.\.\.(?=\s*(?<end>[;,)}]))")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"^#:.*$", RegexOptions.Multiline)]
    private static partial Regex SdkDirective();

    [GeneratedRegex(@"^(namespace|await using) ", RegexOptions.Multiline)]
    private static partial Regex NotScript();

    [GeneratedRegex(@"^// (Better|Fix)\b", RegexOptions.Multiline)]
    private static partial Regex OtherVersion();

    [GeneratedRegex(@"\bCON\d{3}\b")]
    private static partial Regex Rule();
}