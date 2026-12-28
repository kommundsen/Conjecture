// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Conjecture.Generators;

internal static class TypeModelExtractor
{
    internal static readonly SymbolDisplayFormat TypeNameFormat = SymbolHelpers.TypeNameFormat;

    /// <summary>The name of any type as generated code needs it, such as <c>global::System.Collections.Generic.List&lt;int?&gt;</c>.</summary>
    private static readonly SymbolDisplayFormat SourceFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    internal static (TypeModel? Model, ImmutableArray<Diagnostic> Diagnostics) Extract(
        INamedTypeSymbol symbol,
        IReadOnlyDictionary<string, string>? providerRegistry = null)
    {
        return Extract(symbol, providerRegistry, ImmutableHashSet<string>.Empty);
    }

    private static (TypeModel? Model, ImmutableArray<Diagnostic> Diagnostics) Extract(
        INamedTypeSymbol symbol,
        IReadOnlyDictionary<string, string>? providerRegistry,
        ImmutableHashSet<string> recursionStack)
    {
        var location = symbol.Locations.Length > 0 ? symbol.Locations[0] : Location.None;

        var partialCtors = FindPartialConstructors(symbol);

        if (partialCtors.Count > 1)
        {
            return (null, ImmutableArray.Create(Diagnostic.Create(DiagnosticDescriptors.Con203, location)));
        }

        if (partialCtors.Count == 1 && HasPrimaryConstructor(symbol))
        {
            return (null, ImmutableArray.Create(Diagnostic.Create(DiagnosticDescriptors.Con204, location)));
        }

        var bestCtor = FindBestConstructor(symbol);

        var ns = symbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : symbol.ContainingNamespace.ToDisplayString();

        var typeParameters = BuildTypeParameters(symbol);

        var currentFqn = symbol.ToDisplayString(TypeNameFormat);
        var newStack = recursionStack.Add(currentFqn);

        var maxDepth = ReadMaxDepth(symbol);
        var isPartial = IsPartial(symbol);

        List<Diagnostic> warnings = [];
        List<INamedTypeSymbol> arbitraryRefSymbols = [];
        ImmutableArray<MemberModel> members;
        ConstructionMode mode;

        if (partialCtors.Count == 1)
        {
            if (!isPartial)
            {
                return (null, ImmutableArray.Create(Diagnostic.Create(DiagnosticDescriptors.Con201, location, symbol.Name)));
            }

            members = BuildInitPropertyMembers(symbol, warnings, providerRegistry, newStack, arbitraryRefSymbols);
            mode = ConstructionMode.PartialConstructor;
        }
        else if (bestCtor is not null)
        {
            if (!isPartial)
            {
                return (null, ImmutableArray.Create(Diagnostic.Create(DiagnosticDescriptors.Con201, location, symbol.Name)));
            }

            members = BuildMembers(bestCtor, symbol, warnings, providerRegistry, newStack, arbitraryRefSymbols);
            mode = ConstructionMode.Constructor;
        }
        else
        {
            members = BuildInitPropertyMembers(symbol, warnings, providerRegistry, newStack, arbitraryRefSymbols);
            if (members.IsEmpty && !isPartial)
            {
                return (null, ImmutableArray.Create(Diagnostic.Create(DiagnosticDescriptors.Con201, location, symbol.Name)));
            }

            if (members.IsEmpty && !HasNothingToGenerate(symbol))
            {
                return (null, ImmutableArray.Create(Diagnostic.Create(DiagnosticDescriptors.Con200, location, symbol.Name)));
            }

            mode = members.IsEmpty ? ConstructionMode.Constructor : ConstructionMode.ObjectInitializer;
        }

        // Detect mutual recursion: if any [GenerateStrategy] member type (not self-recursive) references
        // back to the current type, and neither has [StrategyMaxDepth], emit CON313.
        if (maxDepth < 0)
        {
            foreach (var refSymbol in arbitraryRefSymbols)
            {
                if (ReadMaxDepth(refSymbol) < 0
                    && TypeReferencesBack(refSymbol, currentFqn))
                {
                    warnings.Add(Diagnostic.Create(
                        DiagnosticDescriptors.Con313MutualRecursionWithoutMaxDepth,
                        location,
                        currentFqn,
                        refSymbol.ToDisplayString(TypeNameFormat)));
                    break;
                }
            }
        }

        TypeModel model = new(
            FullyQualifiedName: currentFqn,
            Namespace: ns,
            TypeName: symbol.Name,
            TypeParameters: typeParameters,
            Members: members,
            ConstructionMode: mode,
            MaxDepth: maxDepth < 0 ? 5 : maxDepth,
            IsPartial: isPartial);

        return (model, warnings.ToImmutableArray());
    }

    private static int ReadMaxDepth(INamedTypeSymbol symbol)
    {
        foreach (var attr in symbol.GetAttributes())
        {
            if (attr.AttributeClass?.ToDisplayString() == "Conjecture.StrategyMaxDepthAttribute"
                && attr.ConstructorArguments.Length == 1
                && attr.ConstructorArguments[0].Value is int depth)
            {
                return depth;
            }
        }

        return -1;
    }

    private static bool TypeReferencesBack(INamedTypeSymbol symbol, string targetFqn)
    {
        var ctor = FindBestConstructor(symbol);
        if (ctor is not null)
        {
            foreach (var param in ctor.Parameters)
            {
                var paramType = param.Type.WithNullableAnnotation(NullableAnnotation.None);
                var fqn = paramType.ToDisplayString(TypeNameFormat);
                if (fqn == targetFqn)
                {
                    return true;
                }
            }
        }

        foreach (var member in symbol.GetMembers())
        {
            if (member is not IPropertySymbol prop)
            {
                continue;
            }

            if (prop.DeclaredAccessibility != Accessibility.Public || prop.SetMethod is null || !prop.SetMethod.IsInitOnly)
            {
                continue;
            }

            var propType = prop.Type.WithNullableAnnotation(NullableAnnotation.None);
            var fqn = propType.ToDisplayString(TypeNameFormat);
            if (fqn == targetFqn)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasModifier(SyntaxTokenList modifiers, SyntaxKind kind)
    {
        foreach (var modifier in modifiers)
        {
            if (modifier.IsKind(kind))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPartial(INamedTypeSymbol symbol)
    {
        foreach (var syntaxRef in symbol.DeclaringSyntaxReferences)
        {
            if (syntaxRef.GetSyntax() is TypeDeclarationSyntax typeDecl)
            {
                if (HasModifier(typeDecl.Modifiers, SyntaxKind.PartialKeyword))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static List<ConstructorDeclarationSyntax> FindPartialConstructors(INamedTypeSymbol symbol)
    {
        List<ConstructorDeclarationSyntax> result = [];
        foreach (var syntaxRef in symbol.DeclaringSyntaxReferences)
        {
            if (syntaxRef.GetSyntax() is TypeDeclarationSyntax typeDecl)
            {
                foreach (var member in typeDecl.Members)
                {
                    if (member is ConstructorDeclarationSyntax ctorDecl
                        && HasModifier(ctorDecl.Modifiers, SyntaxKind.PartialKeyword))
                    {
                        result.Add(ctorDecl);
                    }
                }
            }
        }

        return result;
    }

    private static bool HasPrimaryConstructor(INamedTypeSymbol symbol)
    {
        foreach (var syntaxRef in symbol.DeclaringSyntaxReferences)
        {
            if (syntaxRef.GetSyntax() is TypeDeclarationSyntax { ParameterList: not null })
            {
                return true;
            }
        }

        return false;
    }

    private static IMethodSymbol? FindBestConstructor(INamedTypeSymbol symbol)
    {
        IMethodSymbol? best = null;
        foreach (var ctor in symbol.InstanceConstructors)
        {
            if (ctor.IsImplicitlyDeclared || ctor.DeclaredAccessibility != Accessibility.Public)
            {
                continue;
            }

            if (best is null || ctor.Parameters.Length > best.Parameters.Length)
            {
                best = ctor;
            }
        }

        return best;
    }

    /// <summary>
    /// Whether <paramref name="symbol"/> has the constructor that the compiler adds, and no property that would keep its
    /// default value unnoticed. So a record without parameters, such as a command, needs no values.
    /// </summary>
    private static bool HasNothingToGenerate(INamedTypeSymbol symbol)
    {
        return symbol.InstanceConstructors.Any(ctor => ctor is { DeclaredAccessibility: Accessibility.Public, Parameters.Length: 0 })
            && !symbol.GetMembers().Any(member => member is IPropertySymbol
            {
                IsStatic: false,
                DeclaredAccessibility: Accessibility.Public,
                SetMethod.DeclaredAccessibility: Accessibility.Public,
            });
    }

    private static ImmutableArray<string> BuildTypeParameters(INamedTypeSymbol symbol)
    {
        if (symbol.TypeParameters.IsEmpty)
        {
            return ImmutableArray<string>.Empty;
        }

        var builder = ImmutableArray.CreateBuilder<string>(symbol.TypeParameters.Length);
        foreach (var tp in symbol.TypeParameters)
        {
            builder.Add(tp.Name);
        }

        return builder.ToImmutable();
    }

    private static ImmutableArray<MemberModel> BuildMembers(
        IMethodSymbol ctor,
        INamedTypeSymbol containingType,
        List<Diagnostic> warnings,
        IReadOnlyDictionary<string, string>? providerRegistry,
        ImmutableHashSet<string> recursionStack,
        List<INamedTypeSymbol> arbitraryRefSymbols)
    {
        if (ctor.Parameters.IsEmpty)
        {
            return ImmutableArray<MemberModel>.Empty;
        }

        var builder = ImmutableArray.CreateBuilder<MemberModel>(ctor.Parameters.Length);
        foreach (var param in ctor.Parameters)
        {
            var typeName = param.Type.ToDisplayString(TypeNameFormat);
            (var kind, var innerFqn) = ClassifyMemberType(param.Type, containingType, providerRegistry, recursionStack);

            if (kind == MemberGenerationKind.Unsupported)
            {
                var loc = param.Locations.Length > 0 ? param.Locations[0] : Location.None;
                warnings.Add(Diagnostic.Create(DiagnosticDescriptors.Con202, loc, param.Name, typeName));
            }

            if (kind == MemberGenerationKind.GenerateStrategyReference && param.Type is INamedTypeSymbol refNamed)
            {
                arbitraryRefSymbols.Add(refNamed);
            }

            (var rMin, var rMax, var isValidRange, var sMin, var sMax) = ReadConstraints(param, containingType);
            var (pattern, usesUnicode) = ReadRegex(param, containingType);
            var size = FindSize(param) ?? (FindProperty(containingType, param.Name) is { } property ? FindSize(property) : null);

            builder.Add(new(param.Name, typeName, kind, innerFqn, rMin, rMax, isValidRange, sMin, sMax, pattern, usesUnicode, size));
        }

        return builder.ToImmutable();
    }

    private static ImmutableArray<MemberModel> BuildInitPropertyMembers(
        INamedTypeSymbol symbol,
        List<Diagnostic> warnings,
        IReadOnlyDictionary<string, string>? providerRegistry,
        ImmutableHashSet<string> recursionStack,
        List<INamedTypeSymbol> arbitraryRefSymbols)
    {
        var builder = ImmutableArray.CreateBuilder<MemberModel>();
        foreach (var member in symbol.GetMembers())
        {
            if (member is not IPropertySymbol prop)
            {
                continue;
            }

            if (prop.DeclaredAccessibility != Accessibility.Public)
            {
                continue;
            }

            if (prop.SetMethod is null || !prop.SetMethod.IsInitOnly)
            {
                continue;
            }

            var typeName = prop.Type.ToDisplayString(TypeNameFormat);
            (var kind, var innerFqn) = ClassifyMemberType(prop.Type, symbol, providerRegistry, recursionStack);

            if (kind == MemberGenerationKind.Unsupported)
            {
                var loc = prop.Locations.Length > 0 ? prop.Locations[0] : Location.None;
                warnings.Add(Diagnostic.Create(DiagnosticDescriptors.Con202, loc, prop.Name, typeName));
            }

            if (kind == MemberGenerationKind.GenerateStrategyReference && prop.Type is INamedTypeSymbol refNamed)
            {
                arbitraryRefSymbols.Add(refNamed);
            }

            (var rMin, var rMax, var isValidRange, var sMin, var sMax) = ReadConstraints(prop);
            var (pattern, usesUnicode) = ReadRegex(prop, symbol);

            builder.Add(new(prop.Name, typeName, kind, innerFqn, rMin, rMax, isValidRange, sMin, sMax, pattern, usesUnicode, FindSize(prop)));
        }

        return builder.ToImmutable();
    }

    private static (string? RangeMin, string? RangeMax, bool IsValidRange, int? StringMinLength, int? StringMaxLength)
        ReadConstraints(ISymbol memberSymbol, INamedTypeSymbol? containingType = null)
    {
        string? rangeMin = null;
        string? rangeMax = null;
        int? strMin = null;
        int? strMax = null;

        var hasStrategyRange = false;
        var hasStrategyStringLength = false;

        ApplyAttributeConstraints(
            memberSymbol.GetAttributes(),
            ref rangeMin, ref rangeMax, ref strMin, ref strMax,
            ref hasStrategyRange, ref hasStrategyStringLength);

        // For primary constructor parameters, also check the synthesized property —
        // some attributes targeting [property:] end up there.
        if (memberSymbol is IParameterSymbol paramSym && containingType is not null)
        {
            var synthProp = FindProperty(containingType, paramSym.Name);
            if (synthProp is not null)
            {
                ApplyAttributeConstraints(
                    synthProp.GetAttributes(),
                    ref rangeMin, ref rangeMax, ref strMin, ref strMax,
                    ref hasStrategyRange, ref hasStrategyStringLength);
            }
        }

        return (rangeMin, rangeMax, !hasStrategyRange, strMin, strMax);
    }

    private static IPropertySymbol? FindProperty(INamedTypeSymbol type, string name)
    {
        foreach (var member in type.GetMembers(name))
        {
            if (member is IPropertySymbol property)
            {
                return property;
            }
        }

        return null;
    }

    private static (string? Pattern, bool UsesUnicode) ReadRegex(ISymbol memberSymbol, INamedTypeSymbol containingType)
    {
        return FindRegex(memberSymbol)
            ?? (memberSymbol is IParameterSymbol && FindProperty(containingType, memberSymbol.Name) is { } property
                ? FindRegex(property)
                : null)
            ?? (null, false);
    }

    private static (string? Pattern, bool UsesUnicode)? FindRegex(ISymbol symbol)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == "Conjecture.StrategyRegexAttribute"
                && attribute.ConstructorArguments.Length == 1)
            {
                var usesUnicode = false;
                foreach (var argument in attribute.NamedArguments)
                {
                    usesUnicode |= argument is { Key: "UnicodeCoverage", Value.Value: 1 };
                }

                return (attribute.ConstructorArguments[0].Value as string, usesUnicode);
            }
        }

        return null;
    }

    private static (int Min, int Max)? FindSize(ISymbol symbol)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == "Conjecture.StrategySizeAttribute"
                && attribute.ConstructorArguments.Length == 2
                && attribute.ConstructorArguments[0].Value is int min
                && attribute.ConstructorArguments[1].Value is int max)
            {
                return (min, max);
            }
        }

        return null;
    }

    private static void ApplyAttributeConstraints(
        ImmutableArray<AttributeData> attrs,
        ref string? rangeMin, ref string? rangeMax,
        ref int? strMin, ref int? strMax,
        ref bool hasStrategyRange, ref bool hasStrategyStringLength)
    {
        foreach (var attr in attrs)
        {
            var attrClass = attr.AttributeClass;
            var attrFqn = attrClass?.TypeKind == TypeKind.Error
                ? null
                : attrClass?.ToDisplayString();

            // For resolved attributes, match by FQN.
            // For unresolved (error) attributes, fall back to short-name syntax inspection.
            var shortName = GetAttributeShortName(attr);

            if (attrFqn == "Conjecture.StrategyRangeAttribute")
            {
                if (!hasStrategyRange && attr.ConstructorArguments.Length >= 2)
                {
                    rangeMin = ToLiteral(attr.ConstructorArguments[0].Value);
                    rangeMax = ToLiteral(attr.ConstructorArguments[1].Value);
                    hasStrategyRange = true;
                }
            }
            else if (attrFqn == "Conjecture.StrategyStringLengthAttribute")
            {
                if (!hasStrategyStringLength && attr.ConstructorArguments.Length >= 2)
                {
                    strMin = Convert.ToInt32(attr.ConstructorArguments[0].Value);
                    strMax = Convert.ToInt32(attr.ConstructorArguments[1].Value);
                    hasStrategyStringLength = true;
                }
            }
            else if (!hasStrategyRange
                && (attrFqn == "System.ComponentModel.DataAnnotations.RangeAttribute"
                    || (attrFqn is null && (shortName == "Range" || shortName == "RangeAttribute"))))
            {
                if (attr.ConstructorArguments.Length >= 2)
                {
                    // [Range(typeof(decimal), "0.1", "0.2")] has the type first.
                    var first = attr.ConstructorArguments.Length - 2;
                    rangeMin = ToLiteral(attr.ConstructorArguments[first].Value);
                    rangeMax = ToLiteral(attr.ConstructorArguments[first + 1].Value);
                }
                else if (attrFqn is null)
                {
                    TryReadRangeFromSyntax(attr, ref rangeMin, ref rangeMax);
                }
            }
            else if (!hasStrategyStringLength
                && (attrFqn == "System.ComponentModel.DataAnnotations.StringLengthAttribute"
                    || (attrFqn is null && (shortName == "StringLength" || shortName == "StringLengthAttribute"))))
            {
                if (attr.ConstructorArguments.Length >= 1)
                {
                    strMax = Convert.ToInt32(attr.ConstructorArguments[0].Value);
                    strMin = 0;
                    foreach (var named in attr.NamedArguments)
                    {
                        if (named.Key == "MinimumLength" && named.Value.Value is not null)
                        {
                            strMin = Convert.ToInt32(named.Value.Value);
                        }
                    }

                    hasStrategyStringLength = true;
                }
                else if (attrFqn is null)
                {
                    TryReadStringLengthFromSyntax(attr, ref strMin, ref strMax);
                    hasStrategyStringLength = strMax.HasValue;
                }
            }
        }
    }

    /// <summary>C# code for a limit that an attribute has, with the same type and exact value.</summary>
    private static string? ToLiteral(object? value)
    {
        return value switch
        {
            string text => SymbolDisplay.FormatLiteral(text, quote: true),
            int or long => Convert.ToInt64(value).ToString(CultureInfo.InvariantCulture) + "L",
            ulong number => number.ToString(CultureInfo.InvariantCulture) + "UL",
            double.PositiveInfinity => "double.PositiveInfinity",
            double.NegativeInfinity => "double.NegativeInfinity",
            double number => number.ToString("R", CultureInfo.InvariantCulture) + "D",
            _ => null,
        };
    }

    private static string GetAttributeShortName(AttributeData attr)
    {
        return attr.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax syntax
            ? syntax.Name switch
            {
                SimpleNameSyntax simple => simple.Identifier.Text,
                QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
                _ => string.Empty,
            }
            : attr.AttributeClass?.Name ?? string.Empty;
    }

    private static void TryReadStringLengthFromSyntax(AttributeData attr, ref int? strMin, ref int? strMax)
    {
        if (attr.ApplicationSyntaxReference?.GetSyntax() is not AttributeSyntax syntax
            || syntax.ArgumentList is null)
        {
            return;
        }

        AttributeArgumentSyntax[] args = [.. syntax.ArgumentList.Arguments];
        var posIdx = 0;
        foreach (var arg in args)
        {
            if (arg.NameEquals is not null)
            {
                // Named argument
                var argName = arg.NameEquals.Name.Identifier.Text;
                if (argName == "MinimumLength" && TryParseIntLiteral(arg.Expression, out var minVal))
                {
                    strMin = minVal;
                }
            }
            else
            {
                // Positional: first is maxLength
                if (posIdx == 0 && TryParseIntLiteral(arg.Expression, out var maxVal))
                {
                    strMax = maxVal;
                    strMin ??= 0;
                }

                posIdx++;
            }
        }
    }

    private static void TryReadRangeFromSyntax(AttributeData attr, ref string? rangeMin, ref string? rangeMax)
    {
        if (attr.ApplicationSyntaxReference?.GetSyntax() is not AttributeSyntax syntax
            || syntax.ArgumentList is null)
        {
            return;
        }

        AttributeArgumentSyntax[] args = [.. syntax.ArgumentList.Arguments];
        if (args.Length >= 2
            && TryParseDoubleLiteral(args[0].Expression, out var minVal)
            && TryParseDoubleLiteral(args[1].Expression, out var maxVal))
        {
            rangeMin = ToLiteral(minVal);
            rangeMax = ToLiteral(maxVal);
        }
    }

    private static bool TryParseIntLiteral(ExpressionSyntax expr, out int value)
    {
        if (expr is LiteralExpressionSyntax { Token.Value: int intVal })
        {
            value = intVal;
            return true;
        }

        value = 0;
        return false;
    }

    private static bool TryParseDoubleLiteral(ExpressionSyntax expr, out double value)
    {
        if (expr is LiteralExpressionSyntax literal)
        {
            if (literal.Token.Value is double dVal)
            {
                value = dVal;
                return true;
            }

            if (literal.Token.Value is int iVal)
            {
                value = iVal;
                return true;
            }

            if (literal.Token.Value is float fVal)
            {
                value = fVal;
                return true;
            }
        }

        value = 0;
        return false;
    }

    private static readonly HashSet<string> KnownNonSpecialPrimitives =
    [
        "System.Guid",
        "System.DateTime",
        "System.DateTimeOffset",
        "System.DateOnly",
        "System.TimeOnly",
        "System.TimeSpan",
    ];

    private static (MemberGenerationKind Kind, string InnerFqn) ClassifyMemberType(
        ITypeSymbol type,
        INamedTypeSymbol containingType,
        IReadOnlyDictionary<string, string>? providerRegistry,
        ImmutableHashSet<string> recursionStack)
    {
        if (IsPrimitive(type))
        {
            return (MemberGenerationKind.Primitive, "");
        }

        if (type.TypeKind == TypeKind.Enum)
        {
            return (MemberGenerationKind.Enum, "");
        }

        if (ClassifyMadeOfPrimitives(type) is { } madeOfPrimitives)
        {
            return madeOfPrimitives;
        }

        var typeFqn = type.ToDisplayString(TypeNameFormat);
        if (providerRegistry is not null && providerRegistry.TryGetValue(typeFqn, out var providerFqn))
        {
            return (MemberGenerationKind.ExternalStrategyProvider, providerFqn);
        }

        // The generated provider is internal, so code in another assembly has to look it up.
        if (type is INamedTypeSymbol named
            && SymbolHelpers.HasProvider(named, null)
            && SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, containingType.ContainingAssembly))
        {
            return recursionStack.Contains(typeFqn)
                ? (MemberGenerationKind.Recursive, "")
                : CanGenerate(named, providerRegistry, recursionStack)
                    ? (MemberGenerationKind.GenerateStrategyReference, "")
                    : (MemberGenerationKind.Unsupported, "");
        }

        return BuiltInTypes.IsSupported(type, part => HasWorkingProvider(part, containingType, providerRegistry, recursionStack))
            && !Contains(type, recursionStack, [])
            ? (MemberGenerationKind.BuiltIn, type.ToDisplayString(SourceFormat))
            : (MemberGenerationKind.Unsupported, "");
    }

    /// <summary>Whether a provider can be generated for <paramref name="symbol"/>, so whether other generated code can use it.</summary>
    internal static bool CanGenerate(
        INamedTypeSymbol symbol,
        IReadOnlyDictionary<string, string>? providerRegistry,
        ImmutableHashSet<string>? recursionStack = null)
    {
        if (symbol.IsAbstract)
        {
            return true;
        }

        var (model, _) = Extract(symbol, providerRegistry, recursionStack ?? ImmutableHashSet<string>.Empty);
        return model is not { HasUnsupportedMember: true };
    }

    private static bool HasWorkingProvider(
        ITypeSymbol type,
        INamedTypeSymbol containingType,
        IReadOnlyDictionary<string, string>? providerRegistry,
        ImmutableHashSet<string> recursionStack)
    {
        return SymbolHelpers.HasProvider(type, providerRegistry)
            && (type is not INamedTypeSymbol named
                || providerRegistry?.ContainsKey(type.ToDisplayString(TypeNameFormat)) == true
                || recursionStack.Contains(type.ToDisplayString(TypeNameFormat))
                || !SymbolEqualityComparer.Default.Equals(named.ContainingAssembly, containingType.ContainingAssembly)
                || CanGenerate(named, providerRegistry, recursionStack));
    }

    /// <summary>
    /// Whether a value of <paramref name="type"/> always contains one of <paramref name="targets"/>, so that generating it
    /// wouldn't end. A union ends, because it can pick another case.
    /// </summary>
    private static bool Contains(ITypeSymbol type, ImmutableHashSet<string> targets, HashSet<string> visited)
    {
        var typeFqn = type.ToDisplayString(TypeNameFormat);
        if (targets.Contains(typeFqn))
        {
            return true;
        }

        if (type is INamedTypeSymbol union && BuiltInTypes.IsUnion(union))
        {
            return false;
        }

        if (BuiltInTypes.GetParts(type) is { } parts)
        {
            foreach (var part in parts)
            {
                if (Contains(part, targets, visited))
                {
                    return true;
                }
            }

            return false;
        }

        if (type is INamedTypeSymbol named && SymbolHelpers.HasGenerateStrategyAttribute(named) && visited.Add(typeFqn))
        {
            foreach (var memberType in GetMemberTypes(named))
            {
                if (Contains(memberType, targets, visited))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static IEnumerable<ITypeSymbol> GetMemberTypes(INamedTypeSymbol symbol)
    {
        if (FindBestConstructor(symbol) is { } constructor)
        {
            foreach (var parameter in constructor.Parameters)
            {
                yield return parameter.Type;
            }

            yield break;
        }

        foreach (var member in symbol.GetMembers())
        {
            if (member is IPropertySymbol { DeclaredAccessibility: Accessibility.Public, SetMethod.IsInitOnly: true } property)
            {
                yield return property.Type;
            }
        }
    }

    // These don't need reflection when the tests run.
    private static (MemberGenerationKind Kind, string InnerFqn)? ClassifyMadeOfPrimitives(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named || BuiltInTypes.IsUnion(named) || BuiltInTypes.GetParts(named) is not { } parts)
        {
            return null;
        }

        List<string> names = [];
        foreach (var part in parts)
        {
            if (!IsPrimitive(part) || part.NullableAnnotation == NullableAnnotation.Annotated)
            {
                return null;
            }

            names.Add(part.ToDisplayString(TypeNameFormat));
        }

        return named switch
        {
            { IsTupleType: true } => names.Count is >= 2 and <= 4 ? (MemberGenerationKind.ValueTuple, string.Join("|", names)) : null,
            { Name: "Nullable" } => (MemberGenerationKind.NullableValue, names[0]),
            { Name: "List" or "IReadOnlyList" or "IList" } => (MemberGenerationKind.List, names[0]),
            { Name: "HashSet" or "ISet" or "IReadOnlySet" } => (MemberGenerationKind.Set, names[0]),
            { Name: "ImmutableArray" } => (MemberGenerationKind.ImmutableArray, names[0]),
            { Name: "Dictionary" or "IDictionary" or "IReadOnlyDictionary" } => (MemberGenerationKind.Dictionary, names[0] + "|" + names[1]),
            _ => null,
        };
    }

    /// <summary>
    /// The code for the strategy of a member of a type without <c>[GenerateStrategy]</c>, with the limits that attributes on
    /// <paramref name="member"/> set. Types that aren't built in are looked up when the tests run.
    /// </summary>
    internal static string GetExpression(PlainMember member, INamedTypeSymbol containingType, (int Min, int Max)? defaultSize = null)
    {
        var type = PlainTypes.WithoutAnnotation(member.Type);
        var (kind, innerFqn) = IsPrimitive(type) ? (MemberGenerationKind.Primitive, "")
            : type.TypeKind == TypeKind.Enum ? (MemberGenerationKind.Enum, "")
            : ClassifyMadeOfPrimitives(type) ?? (MemberGenerationKind.BuiltIn, type.ToDisplayString(SourceFormat));
        var (rangeMin, rangeMax, isValidRange, minLength, maxLength) = ReadConstraints(member.Symbol, containingType);
        var (pattern, usesUnicode) = ReadRegex(member.Symbol, containingType);
        var size = FindSize(member.Symbol) ?? (member.Property is { } property ? FindSize(property) : null) ?? defaultSize;

        return StrategyEmitter.ResolveGenExpr(new(
            member.Symbol.Name, type.ToDisplayString(TypeNameFormat), kind, innerFqn, rangeMin, rangeMax, isValidRange, minLength, maxLength, pattern, usesUnicode, size));
    }

    private static bool IsPrimitive(ITypeSymbol type)
    {
        return type.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Byte
            or SpecialType.System_Boolean or SpecialType.System_String
            or SpecialType.System_Double or SpecialType.System_Single or SpecialType.System_Char
            or SpecialType.System_Decimal or SpecialType.System_UInt32 or SpecialType.System_UInt64
            or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_SByte
            || KnownNonSpecialPrimitives.Contains(type.ToDisplayString(TypeNameFormat));
    }
}