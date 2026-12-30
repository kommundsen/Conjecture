// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis;

namespace Conjecture.Generators;

/// <summary>A parameter, property or field that gets a generated value.</summary>
/// <param name="Symbol">The parameter, property or field.</param>
/// <param name="Type">Its type.</param>
/// <param name="Property">The property or field that a test can name to override the values, if there is one.</param>
internal sealed record PlainMember(ISymbol Symbol, ITypeSymbol Type, ISymbol? Property);

/// <summary>How to make values of a type that has no attribute.</summary>
/// <param name="Symbol">The type.</param>
/// <param name="Constructor">The constructor to call, or <see langword="null"/> for an abstract type.</param>
/// <param name="Members">The parameters of the constructor, and then the properties and fields to set.</param>
/// <param name="Subtypes">The types to choose from, for an abstract type or an interface.</param>
/// <param name="Hidden">The types that are missing from <paramref name="Subtypes"/>, because this project can't see them.</param>
/// <param name="Problem">Why there can't be any values, as the end of a sentence about the type.</param>
internal sealed record PlainType(
    INamedTypeSymbol Symbol,
    IMethodSymbol? Constructor,
    IReadOnlyList<PlainMember> Members,
    IReadOnlyList<INamedTypeSymbol> Subtypes,
    IReadOnlyList<INamedTypeSymbol> Hidden,
    string? Problem);

/// <summary>
/// Says how to make values of types that have no attribute, such as the records of the code under test. The generator and the analyzers
/// use it, so it is also compiled into <c>Conjecture.Analyzers</c>.
/// </summary>
internal sealed class PlainTypes(Compilation compilation, Func<INamedTypeSymbol, bool> isClosed)
{
    /// <summary>More than any type needs, so a value of the type never ends.</summary>
    private const int Endless = int.MaxValue;

    // Roslyn 5.0 has no IsClosed, and newer versions hide the attribute that the compiler adds.
    private static readonly Func<INamedTypeSymbol, bool> IsClosed =
        (typeof(INamedTypeSymbol).GetProperty("IsClosed") ?? typeof(ITypeSymbol).GetProperty("IsClosed"))?.GetMethod is { } getter
            ? (Func<INamedTypeSymbol, bool>)getter.CreateDelegate(typeof(Func<INamedTypeSymbol, bool>))
            : static _ => false;

    private readonly IReadOnlyDictionary<string, string> providers = ProviderRegistry.Build(compilation);
    private readonly Dictionary<ITypeSymbol, PlainType?> plainTypes = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ITypeSymbol, IReadOnlyList<ITypeSymbol>> partsOf = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ITypeSymbol, bool> hasOldProvider = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ITypeSymbol, int> heights = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ITypeSymbol> withoutProblem = new(SymbolEqualityComparer.Default);

    /// <summary>The number of the circle that a type is in. Types that can contain each other are in the same one.</summary>
    private readonly Dictionary<ITypeSymbol, int> circles = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ITypeSymbol, int> searchOrder = new(SymbolEqualityComparer.Default);
    private readonly Stack<INamedTypeSymbol> searched = new();
    private readonly Dictionary<IAssemblySymbol, List<INamedTypeSymbol>> concreteTypes = new(SymbolEqualityComparer.Default);
    private readonly Lazy<(Dictionary<ITypeSymbol, INamedTypeSymbol> Providers, List<(INamedTypeSymbol Provider, string Problem)> Problems)> defaults =
        new(() => DefaultStrategies.Find(compilation));

    internal PlainTypes(Compilation compilation)
        : this(compilation, IsClosed)
    {
    }

    /// <summary>The providers with <c>[DefaultStrategy]</c>, by the type that they are for.</summary>
    internal IReadOnlyDictionary<ITypeSymbol, INamedTypeSymbol> Defaults => defaults.Value.Providers;

    internal IReadOnlyList<(INamedTypeSymbol Provider, string Problem)> DefaultProblems => defaults.Value.Problems;

    /// <summary>Whether someone wrote a provider for <paramref name="type"/>, or it has <c>[GenerateStrategy]</c>.</summary>
    internal bool HasProvider(ITypeSymbol type)
    {
        return Defaults.ContainsKey(type) || HasOldProvider(type);
    }

    /// <summary>Whether <paramref name="type"/> has <c>[GenerateStrategy]</c>, or a provider with that attribute.</summary>
    internal bool HasOldProvider(ITypeSymbol type)
    {
        if (!hasOldProvider.TryGetValue(type, out var result))
        {
            result = SymbolHelpers.HasProvider(type, providers);
            hasOldProvider.Add(type, result);
        }

        return result;
    }

    /// <summary>Whether the types in <paramref name="type"/> are all known, so that it isn't <c>List&lt;T&gt;</c> in a generic test.</summary>
    internal static bool IsKnown(ITypeSymbol type)
    {
        return type switch
        {
            ITypeParameterSymbol or IErrorTypeSymbol => false,
            IArrayTypeSymbol array => IsKnown(array.ElementType),
            INamedTypeSymbol named => named.TypeArguments.All(IsKnown) && (named.ContainingType is null || IsKnown(named.ContainingType)),
            _ => true,
        };
    }

    /// <summary>Returns why <paramref name="type"/> has no strategy, as the rest of a sentence that starts with "because", or <see langword="null"/> if it has one.</summary>
    internal string? FindProblem(ITypeSymbol type)
    {
        type = WithoutAnnotation(type);
        HashSet<ITypeSymbol> visited = new(SymbolEqualityComparer.Default);
        if (FindProblem(type, visited) is not { } found)
        {
            withoutProblem.UnionWith(visited);
            return null;
        }

        return found.Member is not null ? $"'{found.Member}' is '{Name(found.Type)}', which {found.Problem}"
            : SymbolEqualityComparer.Default.Equals(found.Type, type) ? $"it {found.Problem}"
            : $"'{Name(found.Type)}' {found.Problem}";
    }

    /// <summary>Returns how to make values of <paramref name="type"/>, or <see langword="null"/> if it isn't a type like that.</summary>
    internal PlainType? Find(ITypeSymbol type)
    {
        if (!plainTypes.TryGetValue(type, out var plain))
        {
            plain = WithoutAnnotation(type) is INamedTypeSymbol { TypeKind: not (TypeKind.Enum or TypeKind.Error) } named
                && !SymbolHelpers.HasProvider(named, null)
                && BuiltInTypes.GetParts(named) is null
                && !BuiltInTypes.IsSupported(named, static _ => false)
                    ? Describe(named)
                    : null;
            plainTypes.Add(type, plain);
        }

        return plain;
    }

    /// <summary>Whether <paramref name="type"/> can be generated, also if it has a provider with <c>[DefaultStrategy]</c>, which can use the generated one.</summary>
    internal bool CanGenerate(PlainType type)
    {
        return withoutProblem.Contains(type.Symbol) || (type.Problem is null
            && FindProblemInside(type, new(SymbolEqualityComparer.Default) { type.Symbol }) is null
            && HeightOf(type.Symbol) != Endless);
    }

    /// <summary>
    /// Finds the closed types that a value of <paramref name="type"/> can contain, and that have subtypes this project can't see. It skips
    /// the types in <paramref name="visited"/>, and adds the others to it.
    /// </summary>
    internal IEnumerable<PlainType> FindIncompleteClosedTypes(ITypeSymbol type, HashSet<ITypeSymbol> visited)
    {
        Stack<ITypeSymbol> next = new([type]);
        while (next.Count > 0)
        {
            foreach (var part in FindPlainParts(next.Pop()))
            {
                if (HasProvider(part) || !visited.Add(part))
                {
                    continue;
                }

                var plain = Find(part)!;
                if (plain.Hidden.Count > 0 && isClosed(part))
                {
                    yield return plain;
                }

                foreach (var inner in plain.Members.Select(static member => member.Type).Concat(plain.Subtypes))
                {
                    next.Push(inner);
                }
            }
        }
    }

    /// <summary>
    /// What to do so that this project can see <paramref name="hidden"/>, which are subtypes of <paramref name="type"/>, as the end of a
    /// sentence that starts with "Make".
    /// </summary>
    internal string HowToShow(INamedTypeSymbol type, IEnumerable<INamedTypeSymbol> hidden)
    {
        return SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) ? "internal or public"
            : hidden.All(IsVisibleToFriends) ? "public, or add [InternalsVisibleTo] for this project"
            : $"public, or write a provider for '{Name(type)}' with [DefaultStrategy]";
    }

    private static bool IsVisibleToFriends(INamedTypeSymbol type)
    {
        return !type.IsFileLocal
            && type.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal
            && (type.ContainingType is not { } outer || IsVisibleToFriends(outer));
    }

    /// <summary>The types that a value of <paramref name="type"/> is made of. For a type that isn't a collection, tuple or union, that is the type itself.</summary>
    internal IReadOnlyList<ITypeSymbol> GetParts(ITypeSymbol type)
    {
        if (!partsOf.TryGetValue(type, out var parts))
        {
            type = WithoutAnnotation(type);
            parts = BuiltInTypes.GetParts(type) is { } direct ? [.. direct.SelectMany(GetParts)] : [type];
            partsOf.Add(type, parts);
        }

        return parts;
    }

    /// <summary>Whether <paramref name="type"/>, which is inside <paramref name="owner"/>, can contain another <paramref name="owner"/>, or be one.</summary>
    internal bool IsInCircle(ITypeSymbol type, INamedTypeSymbol owner)
    {
        var circle = CircleOf(owner);
        return FindPlainParts(type).Any(part => CircleOf(part) == circle);
    }

    /// <summary>The subtypes that end a value of <paramref name="type"/> soonest.</summary>
    internal IReadOnlyList<INamedTypeSymbol> FindEnds(PlainType type)
    {
        var lowest = type.Subtypes.Min(HeightOf);
        return [.. type.Subtypes.Where(subtype => HeightOf(subtype) == lowest)];
    }

    /// <summary>Whether <paramref name="member"/> can be <see langword="null"/> or empty, so that the value can end there.</summary>
    internal static bool CanBeEmpty(PlainMember member)
    {
        return IsNullable(member.Type) || (BuiltInTypes.IsCollection(member.Type) && !HasMinimumSize(member.Symbol));

        static bool HasMinimumSize(ISymbol symbol)
        {
            return symbol.GetAttributes().Any(static a => a is { AttributeClass.Name: "StrategySizeAttribute", ConstructorArguments.Length: 2 } && a.ConstructorArguments[0].Value is > 0);
        }
    }

    internal static bool IsNullable(ITypeSymbol type)
    {
        return type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T || type is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.Annotated };
    }

    internal static ITypeSymbol WithoutAnnotation(ITypeSymbol type)
    {
        return type.WithNullableAnnotation(NullableAnnotation.None);
    }

    private static string Name(ITypeSymbol type)
    {
        return type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
    }

    // The visited types are fine so far, or their problem is found further up.
    private (ITypeSymbol Type, string Problem, string? Member)? FindProblem(ITypeSymbol type, HashSet<ITypeSymbol> visited)
    {
        type = WithoutAnnotation(type);
        if (withoutProblem.Contains(type) || type is ITypeParameterSymbol or IErrorTypeSymbol || HasProvider(type) || !visited.Add(type))
        {
            return null;
        }

        if (BuiltInTypes.GetParts(type) is { } parts)
        {
            foreach (var part in parts)
            {
                if (FindProblem(part, visited) is { } problem)
                {
                    return problem;
                }
            }

            return BuiltInTypes.IsSupported(type, part => !SymbolEqualityComparer.Default.Equals(part, type)) ? null : (type, "needs items that have an order", null);
        }

        if (BuiltInTypes.IsSupported(type, static _ => false))
        {
            return null;
        }

        if (Find(type) is not { } plain)
        {
            return (type, "has no strategy", null);
        }

        if (plain.Problem is not null)
        {
            return (type, plain.Problem, null);
        }

        return FindProblemInside(plain, visited)
            ?? (HeightOf(plain.Symbol) == Endless ? (type, "always contains another one, so its values never end", null) : null);
    }

    private (ITypeSymbol Type, string Problem, string? Member)? FindProblemInside(PlainType plain, HashSet<ITypeSymbol> visited)
    {
        foreach (var member in plain.Members)
        {
            if (FindProblem(member.Type, visited) is { } problem)
            {
                return problem.Member is null ? (problem.Type, problem.Problem, $"{Name(plain.Symbol)}.{member.Symbol.Name}") : problem;
            }
        }

        foreach (var subtype in plain.Subtypes)
        {
            if (FindProblem(subtype, visited) is { } problem)
            {
                return problem;
            }
        }

        return null;
    }

    private PlainType Describe(INamedTypeSymbol type)
    {
        if (type.IsStatic || type.IsRefLikeType || type.TypeKind is not (TypeKind.Class or TypeKind.Struct or TypeKind.Interface))
        {
            return Unusable("is a type that Conjecture can't make values of");
        }

        if (GetRootNamespace(type) == "System")
        {
            return Unusable("is a .NET type without a strategy");
        }

        if (!IsVisible(type))
        {
            return Unusable(SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly)
                ? "is private. Make it internal or public"
                : "isn't public. Make it public, or add [InternalsVisibleTo] for this project");
        }

        if (type.IsAbstract)
        {
            var all = FindSubtypes(type);
            List<INamedTypeSymbol> subtypes = [.. all.Where(IsVisible)];
            var isInterface = type.TypeKind == TypeKind.Interface;
            return subtypes.Count > 0 ? new(type, null, [], subtypes, FindHidden(all, subtypes), null)
                : all.Count > 0 ? Unusable((isInterface
                    ? "is an interface, and this project can't see the types that implement it. "
                    : "is abstract, and this project can't see the types that inherit from it. ")
                    + $"Make them {HowToShow(type, all)}")
                : Unusable(isInterface
                    ? "is an interface, and no type in its project implements it"
                    : "is abstract, and no type in its project inherits from it");
        }

        return FindConstructor(type) is { } constructor
            ? new(type, constructor, FindMembers(type, constructor), [], [], null)
            : Unusable("has no public constructor");

        PlainType Unusable(string problem)
        {
            return new(type, null, [], [], [], problem);
        }
    }

    // A type that inherits from a visible one is left out here, because the test gets values of that one.
    private static IReadOnlyList<INamedTypeSymbol> FindHidden(List<INamedTypeSymbol> all, List<INamedTypeSymbol> visible)
    {
        return all.Count == visible.Count ? []
            : [.. all.Except(visible, SymbolEqualityComparer.Default).Cast<INamedTypeSymbol>()
                .Where(hidden => !visible.Any(type => FindBase(hidden, type.OriginalDefinition) is not null))];
    }

    private static string GetRootNamespace(INamedTypeSymbol type)
    {
        var ns = type.ContainingNamespace;
        while (ns is { IsGlobalNamespace: false, ContainingNamespace.IsGlobalNamespace: false })
        {
            ns = ns.ContainingNamespace;
        }

        return ns.Name;
    }

    private bool IsVisible(ISymbol symbol)
    {
        return compilation.IsSymbolAccessibleWithin(symbol, compilation.Assembly) && symbol is not INamedTypeSymbol { IsFileLocal: true };
    }

    // A public one wins, because an internal one can skip the checks of the public ones.
    private IMethodSymbol? FindConstructor(INamedTypeSymbol type)
    {
        return type.InstanceConstructors
            .Where(constructor => IsVisible(constructor) && !IsCopyConstructor(constructor) && !IsObsoleteError(constructor)
                && constructor.Parameters.All(static p => p.RefKind is RefKind.None or RefKind.In))
            .OrderByDescending(static constructor => constructor.DeclaredAccessibility == Accessibility.Public)
            .ThenByDescending(static constructor => constructor.Parameters.Length)
            .FirstOrDefault();

        bool IsCopyConstructor(IMethodSymbol constructor)
        {
            return constructor.Parameters.Length == 1 && SymbolEqualityComparer.Default.Equals(constructor.Parameters[0].Type, type);
        }
    }

    private static bool IsObsoleteError(ISymbol symbol)
    {
        return symbol.GetAttributes().Any(static a => a is { AttributeClass.Name: "ObsoleteAttribute", ConstructorArguments.Length: 2 } && a.ConstructorArguments[1].Value is true);
    }

    private List<PlainMember> FindMembers(INamedTypeSymbol type, IMethodSymbol constructor)
    {
        List<ISymbol> settable = [];
        HashSet<string> seen = [];
        List<ISymbol> readable = [];
        for (var current = type; current is not null && current.SpecialType == SpecialType.None; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member is not (IPropertySymbol { IsIndexer: false } or IFieldSymbol { IsImplicitlyDeclared: false }) || member.IsStatic || !IsVisible(member) || !seen.Add(member.Name))
                {
                    continue;
                }

                readable.Add(member);
                if (IsSettable(member))
                {
                    settable.Add(member);
                }
            }
        }

        List<PlainMember> members = [];
        foreach (var parameter in constructor.Parameters)
        {
            members.Add(new(parameter, parameter.Type, readable.Find(member => IsSameName(member, parameter))));
        }

        var setsRequired = SymbolHelpers.HasAttribute(constructor, "SetsRequiredMembersAttribute", ns: null);
        foreach (var member in settable)
        {
            if ((IsRequired(member) && !setsRequired) || !constructor.Parameters.Any(parameter => IsSameName(member, parameter)))
            {
                members.Add(new(member, member is IPropertySymbol property ? property.Type : ((IFieldSymbol)member).Type, member));
            }
        }

        return members;
    }

    private bool IsSettable(ISymbol member)
    {
        return !IsObsoleteError(member) && member switch
        {
            IPropertySymbol property => property.SetMethod is { } setter && IsVisible(setter),
            IFieldSymbol field => field is { IsReadOnly: false, IsConst: false },
            _ => false,
        };
    }

    private static bool IsRequired(ISymbol member)
    {
        return member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true };
    }

    private static bool IsSameName(ISymbol member, ISymbol parameter)
    {
        return string.Equals(member.Name, parameter.Name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The concrete types that inherit from <paramref name="type"/> or implement it, also those that this project can't see.</summary>
    private List<INamedTypeSymbol> FindSubtypes(INamedTypeSymbol type)
    {
        if (!concreteTypes.TryGetValue(type.ContainingAssembly, out var candidates))
        {
            candidates = [.. FindConcreteTypes(type.ContainingAssembly.GlobalNamespace)];
            concreteTypes.Add(type.ContainingAssembly, candidates);
        }

        List<INamedTypeSymbol> subtypes = [];
        foreach (var candidate in candidates)
        {
            if (FindBase(candidate, type.OriginalDefinition) is { } found && Match(candidate, found, type) is { } subtype)
            {
                subtypes.Add(subtype);
            }
        }

        return subtypes;
    }

    private static IEnumerable<INamedTypeSymbol> FindConcreteTypes(INamespaceOrTypeSymbol container)
    {
        foreach (var member in container.GetMembers())
        {
            if (member is INamedTypeSymbol { IsAbstract: false, IsStatic: false, TypeKind: TypeKind.Class or TypeKind.Struct } type)
            {
                yield return type;
            }

            if (member is INamespaceOrTypeSymbol inner)
            {
                foreach (var type2 in FindConcreteTypes(inner))
                {
                    yield return type2;
                }
            }
        }
    }

    private static INamedTypeSymbol? FindBase(INamedTypeSymbol type, INamedTypeSymbol definition)
    {
        if (definition.TypeKind == TypeKind.Interface)
        {
            return type.AllInterfaces.FirstOrDefault(i => SymbolEqualityComparer.Default.Equals(i.OriginalDefinition, definition));
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, definition))
            {
                return current;
            }
        }

        return null;
    }

    /// <summary>
    /// Turns <paramref name="subtype"/>, which can be generic such as <c>Success&lt;T&gt;</c>, into a subtype of <paramref name="type"/>, such as
    /// <c>Result&lt;int&gt;</c>. <paramref name="declaredBase"/> is what <paramref name="subtype"/> inherits from, such as <c>Result&lt;T&gt;</c>.
    /// </summary>
    private static INamedTypeSymbol? Match(INamedTypeSymbol subtype, INamedTypeSymbol declaredBase, INamedTypeSymbol type)
    {
        Dictionary<ITypeSymbol, ITypeSymbol> arguments = new(SymbolEqualityComparer.Default);
        return Unify(declaredBase, type) ? Construct(subtype) : null;

        bool Unify(INamedTypeSymbol declared, INamedTypeSymbol wanted)
        {
            for (var i = 0; i < declared.TypeArguments.Length; i++)
            {
                var from = declared.TypeArguments[i];
                var to = wanted.TypeArguments[i];
                if (from is ITypeParameterSymbol)
                {
                    if (arguments.TryGetValue(from, out var known) && !SymbolEqualityComparer.Default.Equals(known, to))
                    {
                        return false;
                    }

                    arguments[from] = to;
                }
                else if (!SymbolEqualityComparer.Default.Equals(from, to))
                {
                    return false;
                }
            }

            return declared.ContainingType is null || wanted.ContainingType is null || Unify(declared.ContainingType, wanted.ContainingType);
        }

        INamedTypeSymbol? Construct(INamedTypeSymbol definition)
        {
            if (definition.ContainingType is { } outer && IsGeneric(outer))
            {
                if (Construct(outer) is not { } constructedOuter)
                {
                    return null;
                }

                definition = constructedOuter.GetTypeMembers(definition.Name, definition.Arity)[0];
            }

            if (definition.Arity == 0)
            {
                return definition;
            }

            List<ITypeSymbol> found = [];
            foreach (var parameter in definition.OriginalDefinition.TypeParameters)
            {
                if (!arguments.TryGetValue(parameter, out var argument))
                {
                    return null;
                }

                found.Add(argument);
            }

            return definition.OriginalDefinition.ContainingType is null || !IsGeneric(definition.OriginalDefinition.ContainingType)
                ? definition.OriginalDefinition.Construct([.. found])
                : definition.ConstructedFrom.Construct([.. found]);
        }
    }

    private static bool IsGeneric(INamedTypeSymbol type)
    {
        return type.IsGenericType || (type.ContainingType is { } outer && IsGeneric(outer));
    }

    private IEnumerable<INamedTypeSymbol> FindPlainParts(ITypeSymbol type)
    {
        return GetParts(type).Where(part => Find(part) is { Problem: null }).Cast<INamedTypeSymbol>();
    }

    private IEnumerable<INamedTypeSymbol> FindNext(INamedTypeSymbol type)
    {
        var plain = Find(type)!;
        return plain.Members.SelectMany(member => FindPlainParts(member.Type)).Concat(plain.Subtypes.SelectMany(FindPlainParts));
    }

    private int CircleOf(INamedTypeSymbol type)
    {
        if (!circles.ContainsKey(type))
        {
            Search(type);
        }

        return circles[type];
    }

    /// <summary>Finds the circles that <paramref name="type"/> leads to, with Tarjan's algorithm. Returns the earliest type that is still open and that it leads back to.</summary>
    private int Search(INamedTypeSymbol type)
    {
        var own = searchOrder.Count;
        var earliest = own;
        searchOrder.Add(type, own);
        searched.Push(type);
        foreach (var next in FindNext(type))
        {
            if (!searchOrder.TryGetValue(next, out var order))
            {
                earliest = Math.Min(earliest, Search(next));
            }
            else if (!circles.ContainsKey(next))
            {
                earliest = Math.Min(earliest, order);
            }
        }

        if (earliest == own)
        {
            INamedTypeSymbol member;
            do
            {
                member = searched.Pop();
                circles.Add(member, own);
            }
            while (!SymbolEqualityComparer.Default.Equals(member, type));
        }

        return earliest;
    }

    private List<INamedTypeSymbol> FindWithoutHeight(INamedTypeSymbol type)
    {
        List<INamedTypeSymbol> found = [type];
        HashSet<ITypeSymbol> seen = new(SymbolEqualityComparer.Default) { type };
        for (var i = 0; i < found.Count; i++)
        {
            foreach (var next in FindNext(found[i]))
            {
                if (!heights.ContainsKey(next) && seen.Add(next))
                {
                    found.Add(next);
                }
            }
        }

        return found;
    }

    /// <summary>How many plain types are inside each other in the smallest value of <paramref name="type"/>.</summary>
    private int HeightOf(INamedTypeSymbol type)
    {
        if (Find(type) is null || Defaults.ContainsKey(type))
        {
            return 0;
        }

        if (!heights.TryGetValue(type, out var height))
        {
            // Every type starts as endless, and gets lower for as long as a type that it needs does.
            var open = FindWithoutHeight(type);

            // The parts that count, once for each type.
            Dictionary<ITypeSymbol, List<ITypeSymbol>> required = new(SymbolEqualityComparer.Default);
            foreach (var each in open)
            {
                heights[each] = Endless;
                required[each] = [.. Find(each)!.Members.Where(static member => !CanBeEmpty(member)).Select(static member => member.Type)];
            }

            // Types that others need come last, so most heights are right after one round.
            open.Reverse();

            for (var changed = true; changed;)
            {
                changed = false;
                foreach (var each in open)
                {
                    var before = heights[each];
                    var subtypes = Find(each)!.Subtypes;
                    var inside = subtypes.Count > 0 ? subtypes.Min(LowestOf) : required[each].Select(LowestOf).DefaultIfEmpty(0).Max();
                    heights[each] = inside == Endless ? Endless : inside + 1;
                    changed |= heights[each] != before;
                }
            }

            height = heights[type];
        }

        return height;
    }

    private int LowestOf(ITypeSymbol type)
    {
        type = WithoutAnnotation(type);
        return HasProvider(type) ? 0
            : type is INamedTypeSymbol union && BuiltInTypes.IsUnion(union) ? 0
            : type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T || BuiltInTypes.IsCollection(type) ? 0
            : BuiltInTypes.GetParts(type) is { } parts ? parts.Max(LowestOf)
            : type is INamedTypeSymbol named && heights.TryGetValue(named, out var height) ? height
            : 0;
    }
}