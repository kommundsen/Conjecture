// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Conjecture.Internal;

/// <summary>Finds the rules of the interfaces that a type implements.</summary>
internal static class InterfaceRule
{
    private const InterfaceRules All = (InterfaceRules)511;
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>Returns the checks for <typeparamref name="T"/>, without the ones of <paramref name="except"/>.</summary>
    [RequiresUnreferencedCode("Looks for the interfaces and operators of a type, which may be trimmed.")]
    [RequiresDynamicCode("Uses MakeGenericMethod to call the static members of interfaces.")]
    internal static List<Action<RuleExample<T>>> FindFor<T>(InterfaceRules except)
        where T : notnull
    {
        if ((except & ~All) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(except), except, "Must be values of InterfaceRules.");
        }

        List<(InterfaceRules Kind, Action<RuleExample<T>> Check)> rules = [];
        var equals = FindEquals<T>();
        if (equals is not null)
        {
            AddEquality(rules, equals);
            AddEqualityOperators(rules, equals);
        }

        if (typeof(IComparable<T>).IsAssignableFrom(typeof(T)))
        {
            AddOrder(rules);
            AddOrderOperators(rules);
            if (equals is not null)
            {
                rules.Add((InterfaceRules.OrderMatchesEquality, WithoutNaN<T>(x => CheckOrderMatchesEquality(x, equals))));
            }
        }

        AddFormatting(rules);
        AddParsing(rules, FindParsers<T>());
        return rules.Count == 0
            ? throw new ArgumentException(
                $"{TypeName.Of(typeof(T))} implements none of the interfaces that have rules, such as IEquatable<{TypeName.Of(typeof(T))}>, and doesn't override Equals, so there is nothing to check.",
                "strategy")
            : rules.All(rule => except.HasFlag(rule.Kind))
                ? throw new ArgumentException($"Leaves out every rule that applies to {TypeName.Of(typeof(T))}, so there is nothing to check.", nameof(except))
                : [.. rules.Where(rule => !except.HasFlag(rule.Kind)).Select(static rule => rule.Check)];
    }

    [RequiresUnreferencedCode("Looks for the interfaces of a type, which may be trimmed.")]
    internal static bool ReadsText<T>()
    {
        return Implements<T>(typeof(IParsable<>)) || Implements<T>(typeof(IUtf8SpanParsable<>));
    }

    /// <summary>The text of a value, or an empty one if it has none.</summary>
    internal static string TextOf<T>(T value)
    {
        try
        {
            return Write(value);
        }
        catch (Exception)
        {
            return "";
        }
    }

    private static string Write<T>(T value)
    {
        return (value is IFormattable formattable ? formattable.ToString(null, Culture) : value?.ToString()) ?? "";
    }

    [RequiresUnreferencedCode("Looks for the methods of a type, which may be trimmed.")]
    private static Func<T, T, bool>? FindEquals<T>()
        where T : notnull
    {
        if (typeof(IEquatable<T>).IsAssignableFrom(typeof(T)))
        {
            return static (a, b) => ((IEquatable<T>)a).Equals(b);
        }

        var overridden = typeof(T).GetMethod(nameof(Equals), [typeof(object)])?.DeclaringType;
        return overridden is null || overridden == typeof(object) || overridden == typeof(ValueType) || overridden == typeof(Enum)
            ? null
            : static (a, b) => a.Equals((object)b);
    }

    private static void AddEquality<T>(List<(InterfaceRules Kind, Action<RuleExample<T>> Check)> rules, Func<T, T, bool> equals)
        where T : notnull
    {
        rules.Add((InterfaceRules.Equality, static x =>
        {
            RuleCheck check = new(InterfaceRules.Equality, "a value isn't equal to null or to an object of another type", 1);
            check.Require(!check.Ask("a.Equals((object)null)", () => x.A.Equals(null)));
            check.Require(!check.Ask("a.Equals(new object())", () => x.A.Equals(new object())));
            if (!typeof(T).IsValueType && x.A is IEquatable<T> equatable)
            {
                check.Require(!check.Ask($"a.Equals(({TypeName.Of(typeof(T))})null)", () => equatable.Equals(default)));
            }
        }));
        rules.Add((InterfaceRules.Equality, WithoutNaN<T>(x =>
        {
            RuleCheck itself = new(InterfaceRules.Equality, "a value is equal to itself", 1);
            itself.Require(itself.Ask("a.Equals(a)", () => equals(x.A, x.A)));

            RuleCheck overloads = new(InterfaceRules.Equality, $"Equals({TypeName.Of(typeof(T))}) and Equals(object) give the same answer", 2);
            overloads.Require(overloads.Ask("a.Equals(b)", () => equals(x.A, x.B)) == overloads.Ask("a.Equals((object)b)", () => x.A.Equals((object)x.B)));

            RuleCheck swapped = new(InterfaceRules.Equality, "a equals b only if b equals a", 2);
            swapped.Require(swapped.Ask("a.Equals(b)", () => equals(x.A, x.B)) == swapped.Ask("b.Equals(a)", () => equals(x.B, x.A)));

            RuleCheck chain = new(InterfaceRules.Equality, "if a equals b and b equals c, a equals c", 3);
            var bothEqual = chain.Ask("a.Equals(b)", () => equals(x.A, x.B)) & chain.Ask("b.Equals(c)", () => equals(x.B, x.C));
            chain.Require(chain.Ask("a.Equals(c)", () => equals(x.A, x.C)) || !bothEqual);
        })));
        rules.Add((InterfaceRules.HashCodes, x =>
        {
            RuleCheck check = new(InterfaceRules.HashCodes, "equal values have equal hash codes", 2);
            var areEqual = check.Ask("a.Equals(b)", () => equals(x.A, x.B));
            var sameHash = check.Ask("a.GetHashCode()", () => x.A.GetHashCode()) == check.Ask("b.GetHashCode()", () => x.B.GetHashCode());
            check.Require(sameHash || !areEqual);
        }));
    }

    [RequiresUnreferencedCode("Looks for the operators of a type, which may be trimmed.")]
    private static void AddEqualityOperators<T>(List<(InterfaceRules Kind, Action<RuleExample<T>> Check)> rules, Func<T, T, bool> equals)
        where T : notnull
    {
        const InterfaceRules kind = InterfaceRules.EqualityOperators;
        if (FindOperator<T>("op_Equality") is not { } equal || FindOperator<T>("op_Inequality") is not { } unequal)
        {
            return;
        }

        rules.Add((kind, WithoutNaN<T>(x =>
        {
            RuleCheck check = new(kind, "== and Equals give the same answer, and != the opposite one", 2);
            var areEqual = check.Ask("a.Equals(b)", () => equals(x.A, x.B));
            check.Require(check.Ask("a == b", () => equal(x.A, x.B)) == areEqual);
            check.Require(check.Ask("a != b", () => unequal(x.A, x.B)) != areEqual);
        })));
        if (!typeof(T).IsValueType)
        {
            rules.Add((kind, x =>
            {
                RuleCheck check = new(kind, "== and != work with null", 1);
                check.Require(!check.Ask("a == null", () => equal(x.A, default)));
                check.Require(!check.Ask("null == a", () => equal(default, x.A)));
                check.Require(check.Ask("a != null", () => unequal(x.A, default)));
                check.Require(check.Ask("null != a", () => unequal(default, x.A)));
            }));
        }
    }

    private static void AddOrder<T>(List<(InterfaceRules Kind, Action<RuleExample<T>> Check)> rules)
        where T : notnull
    {
        const InterfaceRules kind = InterfaceRules.Order;
        if (!typeof(T).IsValueType)
        {
            rules.Add((kind, static x =>
            {
                RuleCheck check = new(kind, "every value comes after null", 1);
                check.Require(check.Ask("a.CompareTo(null)", () => ((IComparable<T>)x.A).CompareTo(default)) > 0);
            }));
        }

        rules.Add((kind, WithoutNaN<T>(static x =>
        {
            RuleCheck swapped = new(kind, "a.CompareTo(b) and b.CompareTo(a) have opposite signs, or both are 0", 2);
            swapped.Require(Math.Sign(AskOrder(swapped, "a", x.A, "b", x.B)) == -Math.Sign(AskOrder(swapped, "b", x.B, "a", x.A)));

            RuleCheck chain = new(kind, "if a isn't after b and b isn't after c, a isn't after c", 3);
            var isSorted = AskOrder(chain, "a", x.A, "b", x.B) <= 0 & AskOrder(chain, "b", x.B, "c", x.C) <= 0;
            chain.Require(AskOrder(chain, "a", x.A, "c", x.C) <= 0 || !isSorted);
        })));
    }

    private static void CheckOrderMatchesEquality<T>(RuleExample<T> x, Func<T, T, bool> equals)
        where T : notnull
    {
        RuleCheck check = new(InterfaceRules.OrderMatchesEquality, "CompareTo returns 0 only for equal values", 2);
        check.Require(AskOrder(check, "a", x.A, "b", x.B) == 0 == check.Ask("a.Equals(b)", () => equals(x.A, x.B)));
    }

    [RequiresUnreferencedCode("Looks for the operators of a type, which may be trimmed.")]
    private static void AddOrderOperators<T>(List<(InterfaceRules Kind, Action<RuleExample<T>> Check)> rules)
        where T : notnull
    {
        (string Sign, Func<T?, T?, bool>? IsTrue, Func<int, bool> Expected)[] operators =
        [
            ("<", FindOperator<T>("op_LessThan"), static order => order < 0),
            (">", FindOperator<T>("op_GreaterThan"), static order => order > 0),
            ("<=", FindOperator<T>("op_LessThanOrEqual"), static order => order <= 0),
            (">=", FindOperator<T>("op_GreaterThanOrEqual"), static order => order >= 0),
        ];
        foreach ((var sign, var isTrue, var expected) in operators.Where(static op => op.IsTrue is not null))
        {
            rules.Add((InterfaceRules.OrderOperators, WithoutNaN<T>(x =>
            {
                RuleCheck check = new(InterfaceRules.OrderOperators, $"{sign} and CompareTo give the same order", 2);
                check.Require(expected(AskOrder(check, "a", x.A, "b", x.B)) == check.Ask($"a {sign} b", () => isTrue!(x.A, x.B)));
            })));
        }
    }

    private static void AddFormatting<T>(List<(InterfaceRules Kind, Action<RuleExample<T>> Check)> rules)
        where T : notnull
    {
        const InterfaceRules kind = InterfaceRules.Formatting;
        if (typeof(ISpanFormattable).IsAssignableFrom(typeof(T)))
        {
            rules.Add((kind, static x => CheckFormat(x.A, "TryFormat", static text => text.ToCharArray(), static text => new(text), static (value, room) =>
                (((ISpanFormattable)value).TryFormat(room, out var count, default, Culture), count))));
        }

        if (typeof(IUtf8SpanFormattable).IsAssignableFrom(typeof(T)))
        {
            rules.Add((kind, static x => CheckFormat(x.A, "TryFormat for UTF-8", Encoding.UTF8.GetBytes, Encoding.UTF8.GetString, static (value, room) =>
                (((IUtf8SpanFormattable)value).TryFormat(room, out var count, default, Culture), count))));
        }
    }

    private static void CheckFormat<T, TUnit>(
        T value, string name, Func<string, TUnit[]> encode, Func<TUnit[], string> decode, Func<T, TUnit[], (bool Fits, int Count)> format)
        where T : notnull
    {
        RuleCheck same = new(InterfaceRules.Formatting, $"{name} writes the same as ToString", 1);
        var text = same.Ask("a.ToString()", () => Write(value));
        if (!IsWellFormed(text))
        {
            return;
        }

        var room = new TUnit[encode(text).Length];
        var count = 0;
        same.Require(same.Ask($"TryFormat, room for {room.Length}", () =>
        {
            (var fits, count) = format(value, room);
            return fits;
        }));
        same.Require(same.Ask("  written", () => decode(room[..count])) == text);
        if (room.Length == 0)
        {
            return;
        }

        RuleCheck small = new(InterfaceRules.Formatting, $"{name} returns false if there is too little room", 1);
        _ = small.Ask("a.ToString()", () => text);
        small.Require(!small.Ask($"TryFormat, room for {room.Length - 1}", () => format(value, new TUnit[room.Length - 1]).Fits));
    }

    [RequiresUnreferencedCode("Looks for the interfaces of a type, which may be trimmed.")]
    [RequiresDynamicCode("Uses MakeGenericMethod to call the static members of interfaces.")]
    private static List<TextParser<T>> FindParsers<T>()
        where T : notnull
    {
        (Type Definition, string Factory)[] interfaces =
        [
            (typeof(IParsable<>), nameof(StringParser)),
            (typeof(ISpanParsable<>), nameof(SpanParser)),
            (typeof(IUtf8SpanParsable<>), nameof(Utf8Parser)),
        ];
        return [.. interfaces.Where(static item => Implements<T>(item.Definition)).Select(static item =>
            typeof(InterfaceRule).GetMethod(item.Factory, BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(typeof(T))
                .CreateDelegate<Func<TextParser<T>>>()())];
    }

    [RequiresUnreferencedCode("Looks for the interfaces of a type, which may be trimmed.")]
    private static bool Implements<T>(Type definition)
    {
        // An interface has no implementation of the static members.
        return !typeof(T).IsInterface && typeof(T).GetInterfaces().Any(type =>
            type.IsGenericType && type.GetGenericTypeDefinition() == definition && type.GenericTypeArguments[0] == typeof(T));
    }

    private static TextParser<T> StringParser<T>()
        where T : IParsable<T>
    {
        return new("string", static text => (T.TryParse(text, Culture, out var value), value), static text => T.Parse(text, Culture));
    }

    private static TextParser<T> SpanParser<T>()
        where T : ISpanParsable<T>
    {
        return new("span", static text => (T.TryParse(text.AsSpan(), Culture, out var value), value), static text => T.Parse(text.AsSpan(), Culture));
    }

    private static TextParser<T> Utf8Parser<T>()
        where T : IUtf8SpanParsable<T>
    {
        return new(
            "UTF-8",
            static text => (T.TryParse(Encoding.UTF8.GetBytes(text ?? ""), Culture, out var value), value),
            static text => T.Parse(Encoding.UTF8.GetBytes(text), Culture));
    }

    private static void AddParsing<T>(List<(InterfaceRules Kind, Action<RuleExample<T>> Check)> rules, List<TextParser<T>> parsers)
        where T : notnull
    {
        const InterfaceRules kind = InterfaceRules.Parsing;
        foreach (var parser in parsers)
        {
            rules.Add((kind, x => CheckParser(x.Text, parser)));
        }

        if (parsers.Count == 0 || parsers[0].Kind != "string")
        {
            return;
        }

        var main = parsers[0];
        rules.Add((kind, _ =>
        {
            RuleCheck check = new(kind, "TryParse returns false for null", 0);
            check.Require(!check.Ask("TryParse(null)", () => main.TryParse(null).IsValid));
        }));
        foreach (var other in parsers.Skip(1))
        {
            rules.Add((kind, x => CheckSameResult(x.Text, main, other)));
        }

        rules.Add((InterfaceRules.TextRoundTrip, x =>
        {
            RuleCheck check = new(InterfaceRules.TextRoundTrip, "Parse can read what ToString writes", 1);
            var text = check.Ask("a.ToString()", () => Write(x.A));
            var parsed = check.Ask("Parse(text)", () => main.Parse(text));
            check.Require(check.Ask("Parse(text).ToString()", () => Write(parsed)) == text);
        }));
    }

    private static void CheckParser<T>(string text, TextParser<T> parser)
    {
        RuleCheck check = new(InterfaceRules.Parsing, $"TryParse and Parse for a {parser.Kind} accept the same, and TryParse never throws", 0);
        _ = check.Ask("text", () => text);
        (var isValid, var value) = AskTryParse(check, text, parser);
        var isParsed = check.TryAsk("Parse(text)", () => parser.Parse(text), out var parsed);
        check.Require(isParsed == isValid && (!isValid || AreSame(value, parsed)));
    }

    private static void CheckSameResult<T>(string text, TextParser<T> main, TextParser<T> other)
    {
        if (!IsWellFormed(text))
        {
            return;
        }

        RuleCheck check = new(InterfaceRules.Parsing, $"TryParse gives the same result for a string and for a {other.Kind}", 0);
        _ = check.Ask("text", () => text);
        (var isValid, var value) = AskTryParse(check, text, main);
        (var isOtherValid, var otherValue) = AskTryParse(check, text, other);
        check.Require(isValid == isOtherValid && (!isValid || AreSame(value, otherValue)));
    }

    private static (bool IsValid, T? Value) AskTryParse<T>(RuleCheck check, string text, TextParser<T> parser)
    {
        T? value = default;
        var isValid = check.Ask($"TryParse({parser.Kind})", () =>
        {
            (var isValid, value) = parser.TryParse(text);
            return isValid;
        });
        if (isValid)
        {
            _ = check.Ask("  value", () => value);
        }

        return (isValid, value);
    }

    /// <summary>Two values without an <c>Equals</c>, or with NaN, are the same when they look the same.</summary>
    private static bool AreSame<T>(T? left, T? right)
    {
        return Equals(left, right) || ValueDisplay.Format(left) == ValueDisplay.Format(right);
    }

    /// <summary>Half of a character that takes two chars can't be written as UTF-8.</summary>
    private static bool IsWellFormed(string text)
    {
        return Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(text)) == text;
    }

    /// <summary>Leaves out values that contain NaN, which isn't equal to itself and has no order.</summary>
    private static Action<RuleExample<T>> WithoutNaN<T>(Action<RuleExample<T>> check)
        where T : notnull
    {
        return x =>
        {
            if (!HasNaN(x.A) && !HasNaN(x.B) && !HasNaN(x.C))
            {
                check(x);
            }
        };
    }

    private static bool HasNaN<T>(T value)
    {
        return ValueDisplay.Format(value).Contains("NaN", StringComparison.Ordinal);
    }

    private static int AskOrder<T>(RuleCheck check, string leftName, T left, string rightName, T right)
    {
        return check.Ask($"{leftName}.CompareTo({rightName})", () => ((IComparable<T>)left!).CompareTo(right));
    }

    [RequiresUnreferencedCode("Looks for the operators of a type, which may be trimmed.")]
    private static Func<T?, T?, bool>? FindOperator<T>(string name)
    {
        return typeof(T).GetMethod(name, BindingFlags.Public | BindingFlags.Static, [typeof(T), typeof(T)]) is { } method && method.ReturnType == typeof(bool)
            ? method.CreateDelegate<Func<T?, T?, bool>>()
            : null;
    }

    /// <summary>The methods of one of the interfaces for parsing. <paramref name="Kind"/> is what they read.</summary>
    private sealed record TextParser<T>(string Kind, Func<string?, (bool IsValid, T? Value)> TryParse, Func<string, T> Parse);
}
