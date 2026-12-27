// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/


using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Conjecture.Core.Tests;

/// <summary>Checks the naming rules for the public API in CONTEXT.md that a machine can check.</summary>
public sealed partial class PublicApiNamingTests
{
    private static readonly Type[] PublicTypes = typeof(Strategy).Assembly.GetExportedTypes();

    private static readonly MethodInfo[] PublicMethods =
    [
        .. PublicTypes.SelectMany(static type =>
            type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)),
    ];

    [GeneratedRegex("Ms$|Secs$|Codepoint|Ipv|Uuid|GenOptions|Cfg|Ctx|^(ct|cfg|ctx|opts|regexp?s|strat)$")]
    private static partial Regex Abbreviation { get; }

    [Fact]
    public void ChangesToAStrategy_AreMethods()
    {
        var properties = PublicMethods
            .Where(static method => method.IsStatic && method.Name.StartsWith("get_", StringComparison.Ordinal))
            .Where(static method => method.GetParameters() is [var first, ..] && IsStrategy(first.ParameterType));

        Assert.Empty(properties.Select(Describe));
    }

    [Fact]
    public void Names_HaveNoAbbreviations()
    {
        var names = PublicMethods
            .SelectMany(static method => method.GetParameters().Select(static parameter => parameter.Name!).Append(method.Name))
            .Concat(PublicTypes.Select(static type => type.Name))
            .Concat(PublicTypes.SelectMany(static type => type.GetProperties()).Select(static property => property.Name))
            .Concat(PublicTypes.Where(static type => type.IsEnum).SelectMany(Enum.GetNames));

        Assert.Empty(names.Where(static name => Abbreviation.IsMatch(name)).Distinct());
    }

    [Fact]
    public void Limits_ComeInPairs_MinimumFirst()
    {
        Assert.Empty(PublicMethods.Where(HasLoneOrReversedMinimum).Select(Describe));
    }

    [Fact]
    public void ExtendedStrategies_AreCalledSource()
    {
        var others = PublicMethods
            .Where(static method => method.IsDefined(typeof(ExtensionAttribute)))
            .Where(static method => method.GetParameters() is [{ Name: not "source" }, ..]);

        Assert.Empty(others.Select(Describe));
    }

    private static bool HasLoneOrReversedMinimum(MethodInfo method)
    {
        string[] names = [.. method.GetParameters().Select(static parameter => parameter.Name!)];

        return names.Index().Any(item =>
            item.Item.StartsWith("min", StringComparison.Ordinal)
            && names.ElementAtOrDefault(item.Index + 1) != string.Concat("max", item.Item.AsSpan(3)));
    }

    private static bool IsStrategy(Type type)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Strategy<>);
    }

    private static string Describe(MethodInfo method)
    {
        return $"{method.DeclaringType!.Name}.{method.Name}";
    }
}
