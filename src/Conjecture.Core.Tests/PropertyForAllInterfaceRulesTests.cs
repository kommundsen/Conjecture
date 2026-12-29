// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Numerics;

namespace Conjecture.Core.Tests;

public class PropertyForAllInterfaceRulesTests
{
    private static readonly Strategy<int> Numbers = Strategy.Integers<int>(-1000, 1000);
    private static readonly Strategy<string> Texts = Strategy.Strings();

    public static TheoryData<ulong> Seeds => [.. Enumerable.Range(1, 5).Select(static seed => (ulong)seed)];

    private static async Task<string> FailsAsync<T>(Strategy<T> strategy, ulong seed = 1, InterfaceRules except = InterfaceRules.None)
        where T : notnull
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllInterfaceRules(strategy, except, new() { Seed = seed }));
        Assert.DoesNotContain("RuleBrokenException", ex.Message);
        return ex.Message;
    }

    private static Task PassesAsync<T>(Strategy<T> strategy, InterfaceRules except = InterfaceRules.None)
        where T : notnull
    {
        return Property.ForAllInterfaceRules(strategy, except, new() { Seed = 1, MaxExamples = 300 });
    }

    [Fact]
    public async Task HashIgnoresNoCase_ShowsTheSmallestValuesAndTheAnswers()
    {
        var message = await FailsAsync(Texts.Select(static text => new CaseInHash(text)));

        Assert.StartsWith("Falsifying example", message);
        Assert.Contains("a = A", message);
        Assert.Contains("b = a", message);
        Assert.DoesNotContain("c = ", message);
        Assert.Contains("Seed = 0x1", message);
        Assert.Contains("Broken rule: equal values have equal hash codes", message);
        Assert.Matches(@"  a\.Equals\(b\) +true", message);
        Assert.Matches(@"  a\.GetHashCode\(\)  -?\d+", message);
        Assert.EndsWith("except: InterfaceRules.HashCodes", message);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task CommonMistakes_AreFoundWithAnySeed(ulong seed)
    {
        Assert.Contains("InterfaceRules.HashCodes", await FailsAsync(Texts.Select(static text => new CaseInHash(text)), seed));
        Assert.Contains("InterfaceRules.EqualityOperators", await FailsAsync(Texts.Select(static text => new CaseInOperator(text)), seed));
        Assert.Contains("InterfaceRules.HashCodes", await FailsAsync(Strategy.Lists(Numbers).Select(static items => new ListInHash(items)), seed));
        Assert.Contains("give the same answer", await FailsAsync(Numbers.Select(static id => new OnlyTypedEquals(id)), seed));
        Assert.Contains("give the same answer", await FailsAsync(Numbers.Select(static id => new WrongTypeInEquals(id)), seed));
        Assert.Contains("a.Equals((NullInEquals)null)", await FailsAsync(Numbers.Select(static id => new NullInEquals(id)), seed));
        Assert.Contains("InvalidCastException", await FailsAsync(Numbers.Select(static id => new CastInEquals(id)), seed));
        Assert.Contains("null == a", await FailsAsync(Numbers.Select(static id => new NullInOperator(id)), seed));
        Assert.Contains("every value comes after null", await FailsAsync(Numbers.Select(static id => new NullInOrder(id)), seed));
        Assert.Contains("InterfaceRules.Order", await FailsAsync(Strategy.Integers<int>().Select(static priority => new Subtracts(priority)), seed));
        Assert.Contains("InterfaceRules.OrderMatchesEquality", await FailsAsync(
            Strategy.Tuples(Numbers, Numbers).Select(static x => new SortedByFirst(x.Item1, x.Item2)), seed));
        Assert.Contains("InterfaceRules.HashCodes", await FailsAsync(
            Strategy.Tuples(Numbers, Numbers).Select(static x => new ForgetsFirst(x.Item1, x.Item2)), seed));
        Assert.Contains("InterfaceRules.OrderOperators", await FailsAsync(Numbers.Select(static id => new WrongOperator(id)), seed));
        Assert.Contains("InterfaceRules.TextRoundTrip", await FailsAsync(Numbers.Select(static id => new RecordText(id)), seed));
        Assert.Contains("InterfaceRules.Parsing", await FailsAsync(Numbers.Select(static id => new ThrowingTryParse(id)), seed));
        Assert.Contains("InterfaceRules.Formatting", await FailsAsync(Numbers.Select(static id => new ShortFormat(id)), seed));
        Assert.Contains("InterfaceRules.Parsing", await FailsAsync(Numbers.Select(static id => new OtherSpanParse(id)), seed));
        Assert.Contains("InterfaceRules.Parsing", await FailsAsync(Numbers.Select(static id => new OtherUtf8Parse(id)), seed));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task MistakesInRareTexts_AreFoundWithAnySeed(ulong seed)
    {
        Assert.Contains("IndexOutOfRangeException", await FailsAsync(Numbers.Select(static id => new ThrowsOnEmpty(id)), seed));
        Assert.Contains("InterfaceRules.Parsing", await FailsAsync(Numbers.Select(static id => new TrimsInTryParse(id)), seed));
    }

    [Fact]
    public async Task EqualityWithATolerance_IsFound()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllInterfaceRules(
            Strategy.Integers<int>(-100_000, 100_000).Select(static id => new Near(id)), settings: new() { Seed = 1, MaxExamples = 3000 }));

        Assert.Contains("Broken rule: ", ex.Message);
    }

    [Fact]
    public async Task MemberThrows_KeepsTheException()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllInterfaceRules(Numbers.Select(static id => new NullInEquals(id)), settings: new() { Seed = 1 }));

        Assert.IsType<NullReferenceException>(ex.InnerException);
    }

    [Fact]
    public async Task WrongAnswer_HasNoInnerException()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllInterfaceRules(Texts.Select(static text => new CaseInHash(text)), settings: new() { Seed = 1 }));

        Assert.Null(ex.InnerException);
    }

    [Fact]
    public async Task RuleIsLeftOut_Passes()
    {
        var strategy = Strategy.Tuples(Numbers, Numbers).Select(static x => new SortedByFirst(x.Item1, x.Item2));

        await PassesAsync(strategy, InterfaceRules.OrderMatchesEquality);
    }

    [Fact]
    public async Task CorrectTypes_Pass()
    {
        await PassesAsync(Strategy.Guids().Select(static id => new OrderId(id)));
        await PassesAsync(Texts.Select(static text => new Name(text)));
        await PassesAsync(Strategy.Tuples(Strategy.Doubles(), Strategy.Doubles()).Select(static x => new Position(x.Item1, x.Item2)));
        await PassesAsync(Strategy.Tuples(Numbers, Numbers).Select(static x => new Release(x.Item1, x.Item2)));
    }

    [Fact]
    public async Task NumbersOfDotNet_Pass()
    {
        await PassesAsync(Strategy.Integers<int>());
        await PassesAsync(Strategy.Doubles());
        await PassesAsync(Strategy.Halves());
        await PassesAsync(Strategy.Decimals());
        await PassesAsync(Strategy.Integers<long>().Select(static x => (BigInteger)x * x));
        await PassesAsync(Strategy.Integers<long>().Select(static x => (Int128)x * x));
    }

    [Fact]
    public async Task OtherTypesOfDotNet_Pass()
    {
        await PassesAsync(Strategy.Guids());
        await PassesAsync(Strategy.DateTimes());
        await PassesAsync(Strategy.DateTimeOffsets());
        await PassesAsync(Strategy.DateOnlys());
        await PassesAsync(Strategy.TimeOnlys());
        await PassesAsync(Strategy.TimeSpans());
        await PassesAsync(Strategy.Versions());
        await PassesAsync(Strategy.IPAddresses());
        await PassesAsync(Strategy.Runes());
        await PassesAsync(Strategy.Uris());
        await PassesAsync(Strategy.Booleans());
    }

    [Fact]
    public async Task NothingToCheck_Throws()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => PassesAsync(Numbers.Select(static _ => new Plain())));

        Assert.Equal("strategy", ex.ParamName);
        Assert.Contains("Plain implements none of the interfaces", ex.Message);
    }

    [Fact]
    public async Task EverythingLeftOut_Throws()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => PassesAsync(Numbers.Select(static id => new NullInOrder(id)), InterfaceRules.Order));

        Assert.Equal("except", ex.ParamName);
    }

    [Fact]
    public async Task UnknownRule_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => PassesAsync(Numbers, (InterfaceRules)4096));
    }

    [Fact]
    public async Task OtherCaseIsRefused_UsesTheSameValueAgain()
    {
        await PassesAsync(Strategy.Strings("abAB", 1, 5).Where(static text => !text.Contains('B')).Select(static text => new Name(text)));
    }

    [Fact]
    public async Task TwoRulesBroken_ShowsBoth()
    {
        var message = await FailsAsync(Numbers.Select(static id => new BrokenForSome(id)));

        Assert.StartsWith("Found 2 different failures.", message);
        Assert.Contains("InterfaceRules.HashCodes", message);
        Assert.Contains("InterfaceRules.Equality", message);
    }

    [Fact]
    public async Task KnownBug_Passes()
    {
        await Property.ForAll(
            Strategy.Booleans(),
            static async hasBug =>
            {
                if (!hasBug)
                {
                    return;
                }

                Property.KnownBug("Equals fails for null", static ex => ex is NullReferenceException);
                await Property.ForAllInterfaceRules(Numbers.Select(static id => new NullInEquals(id)));
            },
            new() { Seed = 1, MaxExamples = 2 });
    }

    [Fact]
    public async Task StrategyThrows_SaysThatNoValueCouldBeMade()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllInterfaceRules(
            Strategy.Integers(0, 100).Select(static id => id >= 10 ? throw new ArgumentException("Too large.") : id),
            settings: new() { Seed = 1, SaveExamples = false }));

        Assert.StartsWith("No value could be made, because the strategy threw an exception.", failure.Message);
        Assert.DoesNotContain("Falsifying", failure.Message);

        // xUnit only indents lines that end like those of the operating system.
        Assert.DoesNotContain("\n", failure.Message.Replace(Environment.NewLine, "", StringComparison.Ordinal));
        Assert.EndsWith("Use a strategy that only makes values that the type accepts.", failure.Message);
        Assert.IsType<ArgumentException>(failure.InnerException);
    }

    [Fact]
    public async Task Cancelled_Throws()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Property.ForAllInterfaceRules(Numbers, cancellationToken: new(canceled: true)));
    }

    [Fact]
    public async Task NoStrategy_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => Property.ForAllInterfaceRules<int>(null!));
    }

    private sealed class Plain;

    private readonly record struct OrderId(Guid Value);

    private readonly record struct Position(double X, double Y);

    private readonly record struct Release(int Major, int Minor) : IComparable<Release>
    {
        public int CompareTo(Release other)
        {
            return (Major, Minor).CompareTo((other.Major, other.Minor));
        }
    }

    private sealed class Name(string text) : IEquatable<Name>
    {
        private readonly string text = text;

        public bool Equals(Name? other)
        {
            return other is not null && text.Equals(other.text, StringComparison.OrdinalIgnoreCase);
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as Name);
        }

        public override int GetHashCode()
        {
            return text.GetHashCode(StringComparison.OrdinalIgnoreCase);
        }
    }

    private readonly struct CaseInHash(string text) : IEquatable<CaseInHash>
    {
        private readonly string text = text;

        public bool Equals(CaseInHash other)
        {
            return text.Equals(other.text, StringComparison.OrdinalIgnoreCase);
        }

        public override bool Equals(object? obj)
        {
            return obj is CaseInHash other && Equals(other);
        }

        public override int GetHashCode()
        {
            return text.GetHashCode(StringComparison.Ordinal);
        }

        public override string ToString()
        {
            return text;
        }
    }

    private readonly struct CaseInOperator(string text) : IEquatable<CaseInOperator>
    {
        private readonly string text = text;

        public static bool operator ==(CaseInOperator left, CaseInOperator right)
        {
            return left.text == right.text;
        }

        public static bool operator !=(CaseInOperator left, CaseInOperator right)
        {
            return !(left == right);
        }

        public bool Equals(CaseInOperator other)
        {
            return text.Equals(other.text, StringComparison.OrdinalIgnoreCase);
        }

        public override bool Equals(object? obj)
        {
            return obj is CaseInOperator other && Equals(other);
        }

        public override int GetHashCode()
        {
            return text.GetHashCode(StringComparison.OrdinalIgnoreCase);
        }
    }

    private sealed record ListInHash(List<int> Items)
    {
        public bool Equals(ListInHash? other)
        {
            return other is not null && Items.SequenceEqual(other.Items);
        }

        public override int GetHashCode()
        {
            return Items.GetHashCode();
        }
    }

#pragma warning disable CA1067 // Equals(object) is missing on purpose
    private sealed class OnlyTypedEquals(int id) : IEquatable<OnlyTypedEquals>
    {
        private readonly int id = id;

        public bool Equals(OnlyTypedEquals? other)
        {
            return other is not null && id == other.id;
        }
    }
#pragma warning restore CA1067

    private readonly struct WrongTypeInEquals(int id) : IEquatable<WrongTypeInEquals>
    {
        private readonly int id = id;

        public bool Equals(WrongTypeInEquals other)
        {
            return id == other.id;
        }

        public override bool Equals(object? obj)
        {
            return obj is int other && other == id;
        }

        public override int GetHashCode()
        {
            return id;
        }
    }

    private sealed class NullInEquals(int id) : IEquatable<NullInEquals>
    {
        private readonly int id = id;

        public bool Equals(NullInEquals? other)
        {
            return id == other!.id;
        }

        public override bool Equals(object? obj)
        {
            return obj is NullInEquals other && Equals(other);
        }

        public override int GetHashCode()
        {
            return id;
        }
    }

    private readonly struct CastInEquals(int id) : IEquatable<CastInEquals>
    {
        private readonly int id = id;

        public bool Equals(CastInEquals other)
        {
            return id == other.id;
        }

        public override bool Equals(object? obj)
        {
            return obj is not null && Equals((CastInEquals)obj);
        }

        public override int GetHashCode()
        {
            return id;
        }
    }

    private sealed class NullInOperator(int id) : IEquatable<NullInOperator>
    {
        private readonly int id = id;

        public static bool operator ==(NullInOperator left, NullInOperator right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(NullInOperator left, NullInOperator right)
        {
            return !(left == right);
        }

        public bool Equals(NullInOperator? other)
        {
            return other is not null && id == other.id;
        }

        public override bool Equals(object? obj)
        {
            return Equals(obj as NullInOperator);
        }

        public override int GetHashCode()
        {
            return id;
        }
    }

    private sealed class NullInOrder(int id) : IComparable<NullInOrder>
    {
        private readonly int id = id;

        public int CompareTo(NullInOrder? other)
        {
            return id.CompareTo(other!.id);
        }
    }

    private readonly struct Subtracts(int priority) : IComparable<Subtracts>
    {
        private readonly int priority = priority;

        public int CompareTo(Subtracts other)
        {
            return unchecked(priority - other.priority);
        }
    }

    private readonly record struct SortedByFirst(int First, int Second) : IComparable<SortedByFirst>
    {
        public int CompareTo(SortedByFirst other)
        {
            return First.CompareTo(other.First);
        }
    }

    private readonly record struct ForgetsFirst(int First, int Second)
    {
        public bool Equals(ForgetsFirst other)
        {
            return Second == other.Second;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(First, Second);
        }
    }

    private readonly record struct WrongOperator(int Id) : IComparable<WrongOperator>
    {
        public static bool operator <(WrongOperator left, WrongOperator right)
        {
            return left.Id < right.Id;
        }

        public static bool operator >(WrongOperator left, WrongOperator right)
        {
            return left.Id >= right.Id;
        }

        public int CompareTo(WrongOperator other)
        {
            return Id.CompareTo(other.Id);
        }
    }

    private readonly record struct RecordText(int Id) : IParsable<RecordText>
    {
        public static RecordText Parse(string s, IFormatProvider? provider)
        {
            return new(int.Parse(s, provider));
        }

        public static bool TryParse(string? s, IFormatProvider? provider, out RecordText result)
        {
            var isValid = int.TryParse(s, provider, out var id);
            result = new(id);
            return isValid;
        }
    }

    private readonly record struct ThrowingTryParse(int Id) : IParsable<ThrowingTryParse>
    {
        public static ThrowingTryParse Parse(string s, IFormatProvider? provider)
        {
            return new(int.Parse(s, provider));
        }

        public static bool TryParse(string? s, IFormatProvider? provider, out ThrowingTryParse result)
        {
            result = string.IsNullOrEmpty(s) ? default : Parse(s, provider);
            return !string.IsNullOrEmpty(s);
        }

        public override string ToString()
        {
            return Id.ToString(CultureInfo.InvariantCulture);
        }
    }

    private readonly record struct ThrowsOnEmpty(int Id) : IParsable<ThrowsOnEmpty>
    {
        public static ThrowsOnEmpty Parse(string s, IFormatProvider? provider)
        {
            return new(int.Parse(s, NumberStyles.AllowLeadingSign, provider));
        }

        public static bool TryParse(string? s, IFormatProvider? provider, out ThrowsOnEmpty result)
        {
            result = default;
            if (s is null || (s[0] != '-' && !char.IsAsciiDigit(s[0])) || !int.TryParse(s, NumberStyles.AllowLeadingSign, provider, out var id))
            {
                return false;
            }

            result = new(id);
            return true;
        }

        public override string ToString()
        {
            return Id.ToString(CultureInfo.InvariantCulture);
        }
    }

    private readonly record struct TrimsInTryParse(int Id) : IParsable<TrimsInTryParse>
    {
        public static TrimsInTryParse Parse(string s, IFormatProvider? provider)
        {
            return new(int.Parse(s, NumberStyles.AllowLeadingSign, provider));
        }

        public static bool TryParse(string? s, IFormatProvider? provider, out TrimsInTryParse result)
        {
            var isNumber = int.TryParse(s?.Trim(), NumberStyles.AllowLeadingSign, provider, out var id);
            result = new(id);
            return isNumber;
        }

        public override string ToString()
        {
            return Id.ToString(CultureInfo.InvariantCulture);
        }
    }

    private readonly struct Near(int id) : IEquatable<Near>
    {
        private readonly int id = id;

        public bool Equals(Near other)
        {
            return Math.Abs(id - other.id) <= 1;
        }

        public override bool Equals(object? obj)
        {
            return obj is Near other && Equals(other);
        }

        public override int GetHashCode()
        {
            return id;
        }
    }

    private readonly record struct ShortFormat(int Id) : ISpanFormattable
    {
        public string ToString(string? format, IFormatProvider? formatProvider)
        {
            return $"#{Id}";
        }

        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
        {
            return Id.TryFormat(destination, out charsWritten, format, provider);
        }
    }

    private readonly record struct OtherSpanParse(int Id) : ISpanParsable<OtherSpanParse>
    {
        public static OtherSpanParse Parse(string s, IFormatProvider? provider)
        {
            return new(int.Parse(s, NumberStyles.AllowLeadingSign, provider));
        }

        public static bool TryParse(string? s, IFormatProvider? provider, out OtherSpanParse result)
        {
            var isValid = int.TryParse(s, NumberStyles.AllowLeadingSign, provider, out var id);
            result = new(id);
            return isValid;
        }

        public static OtherSpanParse Parse(ReadOnlySpan<char> s, IFormatProvider? provider)
        {
            return new(int.Parse(s, NumberStyles.None, provider));
        }

        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out OtherSpanParse result)
        {
            var isValid = int.TryParse(s, NumberStyles.None, provider, out var id);
            result = new(id);
            return isValid;
        }

        public override string ToString()
        {
            return Id.ToString(CultureInfo.InvariantCulture);
        }
    }

    private readonly record struct OtherUtf8Parse(int Id) : IParsable<OtherUtf8Parse>, IUtf8SpanParsable<OtherUtf8Parse>
    {
        public static OtherUtf8Parse Parse(string s, IFormatProvider? provider)
        {
            return new(int.Parse(s, provider));
        }

        public static bool TryParse(string? s, IFormatProvider? provider, out OtherUtf8Parse result)
        {
            var isValid = int.TryParse(s, provider, out var id);
            result = new(id);
            return isValid;
        }

        public static OtherUtf8Parse Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider)
        {
            return new(Math.Abs(int.Parse(utf8Text, provider)));
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider? provider, out OtherUtf8Parse result)
        {
            var isValid = int.TryParse(utf8Text, provider, out var id);
            result = new(Math.Abs(id));
            return isValid;
        }

        public override string ToString()
        {
            return Id.ToString(CultureInfo.InvariantCulture);
        }
    }

    private readonly struct BrokenForSome(int id) : IEquatable<BrokenForSome>
    {
        private readonly int id = id;

        public bool Equals(BrokenForSome other)
        {
            return id == other.id;
        }

        public override bool Equals(object? obj)
        {
            return obj is BrokenForSome other && Equals(other) && id < 500;
        }

        public override int GetHashCode()
        {
            return id % 10 == 7 ? throw new NotSupportedException() : id;
        }
    }
}