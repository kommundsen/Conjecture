// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests;

public class PropertyForAllEqualTests
{
    private static readonly Strategy<int> Numbers = Strategy.Integers<int>(0, 1000);
    private static readonly ConjectureSettings Settings = new() { Seed = 1 };

    private static async Task<PropertyFailedException> FailsAsync<TResult>(
        Func<int, TResult> expected, Func<int, TResult> actual, IEqualityComparer<TResult>? comparer = null)
    {
        return await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllEqual(Numbers, expected, actual, comparer, Settings));
    }

    [Fact]
    public async Task ForAllEqual_SameResults_Passes()
    {
        await Property.ForAllEqual(Numbers, static x => x * 2, static x => x + x, settings: Settings);
    }

    [Fact]
    public async Task ForAllEqual_OtherResult_ShowsTheSmallestInputAndBothAnswers()
    {
        var ex = await FailsAsync(static x => x, static x => x > 100 ? x + 1 : x);

        Assert.Contains("value = 101", ex.Message);
        Assert.Contains("Seed = 0x1", ex.Message);
        Assert.Contains("  expected  101", ex.Message);
        Assert.Contains("  actual    102", ex.Message);
        Assert.DoesNotContain("First difference", ex.Message);
        Assert.Null(ex.InnerException);
    }

    [Fact]
    public async Task ForAllEqual_OnlyNewCodeThrows_ShowsAndKeepsTheException()
    {
        var ex = await FailsAsync(static x => x, static x => x > 100 ? throw new FormatException("too large") : x);

        Assert.Contains("  expected  101", ex.Message);
        Assert.Contains("  actual    FormatException: too large", ex.Message);
        Assert.IsType<FormatException>(ex.InnerException);
    }

    [Fact]
    public async Task ForAllEqual_WrongResultAndException_ShowsBoth()
    {
        var ex = await FailsAsync(static x => x, WrongForSome);

        Assert.StartsWith("Found 2 different failures.", ex.Message);
        Assert.Contains("  actual    -1", ex.Message);
        Assert.Contains("  actual    FormatException: too large", ex.Message);
        Assert.DoesNotContain("AnswersDifferException", ex.Message);
    }

    [Fact]
    public async Task ForAllEqual_KnownBug_LooksAtWhatTheCodeThrew()
    {
        var ex = await FailsAsync(static x => x, static x =>
        {
            Property.KnownBug("#1", static exception => exception is FormatException);
            return WrongForSome(x);
        });

        Assert.StartsWith("Falsifying example", ex.Message);
        Assert.Contains("  actual    -1", ex.Message);
    }

    private static int WrongForSome(int x)
    {
        return x > 500 ? throw new FormatException("too large") : x % 10 == 7 ? -1 : x;
    }

    [Fact]
    public async Task ForAllEqual_OnlyOldCodeThrows_Fails()
    {
        var ex = await FailsAsync(static x => x > 100 ? throw new FormatException("too large") : x, static x => x);

        Assert.Contains("  expected  FormatException: too large", ex.Message);
        Assert.IsType<FormatException>(ex.InnerException);
    }

    [Fact]
    public async Task ForAllEqual_OtherTypeOfException_Fails()
    {
        var ex = await FailsAsync<int>(
            static x => x > 100 ? throw new ArgumentException("old") : x, static x => x > 100 ? throw new ArgumentNullException("new") : x);

        Assert.Contains("  expected  ArgumentException: old", ex.Message);
        Assert.IsType<ArgumentNullException>(ex.InnerException);
    }

    [Fact]
    public async Task ForAllEqual_SameTypeOfException_Passes()
    {
        await Property.ForAllEqual(
            Numbers,
            static x => x > 100 ? throw new FormatException("old") : x,
            static x => x > 100 ? throw new FormatException("new") : x,
            settings: Settings);
    }

    [Fact]
    public async Task ForAllEqual_BothAlwaysThrow_SaysThatNothingWasCompared()
    {
        static int Broken(int _)
        {
            throw new FormatException("broken");
        }

        var ex = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAllEqual(Numbers, Broken, Broken, settings: Settings));

        Assert.Contains("no result was compared", ex.Message);
        Assert.Contains("System.FormatException: broken", ex.Message);
    }

    [Fact]
    public async Task ForAllEqual_CodeThatChangesItsInput_GivesEachItsOwn()
    {
        await Property.ForAllEqual(
            Strategy.Lists(Numbers),
            static list =>
            {
                list.Add(1);
                return list;
            },
            static list => [.. list, 1],
            settings: Settings);
    }

    [Fact]
    public async Task ForAllEqual_OnlyNewCodeChangesItsInput_ShowsTheUnchangedInput()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllEqual(
            Strategy.Lists(Numbers, minSize: 1),
            static list => list,
            static list =>
            {
                list.Clear();
                return list;
            },
            settings: Settings));

        Assert.Contains("value = [0]", ex.Message);
        Assert.Contains("  actual    []", ex.Message);
    }

    [Fact]
    public async Task ForAllEqual_LazySequenceThatThrows_CountsAsAnException()
    {
        var ex = await FailsAsync(
            static x => Enumerable.Range(0, 3), static x => Enumerable.Range(0, 3).Select(i => x > 100 ? throw new FormatException() : i));

        Assert.IsType<FormatException>(ex.InnerException);
    }

    [Fact]
    public async Task ForAllEqual_DifferenceInsideOfTheResult_SaysWhere()
    {
        var ex = await FailsAsync(
            static x => new List<Line> { new("a", [1]), new("b", [2, x]) },
            static x => [new("a", [1]), new("b", [2, Math.Min(x, 100)])]);

        Assert.Contains("First difference, at [1].Amounts[1]: 100, not 101", ex.Message);
    }

    [Fact]
    public async Task ForAllEqual_DifferenceInAProperty_StartsWithItsName()
    {
        var ex = await FailsAsync(static x => new Line("a", [x]), static x => new Line("b", [x]));

        Assert.Contains("First difference, at Name: \"b\", not \"a\"", ex.Message);
    }

    [Fact]
    public async Task ForAllEqual_Comparer_Decides()
    {
        var closeTo = EqualityComparer<double>.Create(static (x, y) => Math.Abs(x - y) < 0.01);

        await Property.ForAllEqual(Numbers, static x => x / 3.0, static x => (x / 3.0) + 0.001, closeTo, Settings);
        var ex = await FailsAsync(static x => x / 3.0, static x => (x / 3.0) + 0.1, closeTo);
        Assert.Contains("value = 0", ex.Message);
    }

    [Fact]
    public async Task ForAllEqual_ResultsThatCannotBeCompared_SuggestsAComparer()
    {
        var ex = await FailsAsync(static _ => new object(), static _ => new object());

        Assert.Contains("They look the same", ex.Message);
        Assert.Contains("Pass a comparer", ex.Message);
    }

    [Fact]
    public async Task ForAllEqual_AsyncCode_ComparesTheResults()
    {
        await Property.ForAllEqual(Numbers, static x => Task.FromResult(x), static async x =>
        {
            await Task.Yield();
            return x;
        }, settings: Settings);
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllEqual(Numbers, static x => Task.FromResult(x), static async x =>
        {
            await Task.Yield();
            return x > 100 ? throw new FormatException() : x;
        }, settings: Settings));

        Assert.Contains("value = 101", ex.Message);
        Assert.IsType<FormatException>(ex.InnerException);
    }

    [Fact]
    public async Task ForAllEqual_ValueTask_ComparesTheResults()
    {
        await Property.ForAllEqual(Numbers, static x => ValueTask.FromResult(x), static x => new ValueTask<int>(Task.FromResult(x)), settings: Settings);
        await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllEqual(Numbers, static x => ValueTask.FromResult(x), static x => ValueTask.FromResult(x + 1), settings: Settings));
    }

    [Fact]
    public async Task ForAllEqual_TaskWithoutResult_ComparesExceptions()
    {
        await Property.ForAllEqual(Numbers, static _ => Task.CompletedTask, static async _ => await Task.Yield(), settings: Settings);
        await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllEqual(
            Numbers, static _ => Task.CompletedTask, static x => x > 100 ? Task.FromException(new FormatException()) : Task.CompletedTask, settings: Settings));
    }

    [Fact]
    public async Task ForAllEqual_Assume_RejectsTheExample()
    {
        await Property.ForAllEqual(
            Numbers,
            static x => x,
            static x =>
            {
                Property.Assume(x % 2 == 0);
                return x / 2 * 2;
            },
            settings: Settings);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForAllEqual_NumberInOneImplementation_IsTried(bool isInOldCode)
    {
        Func<int, int> special = Special;
        static int Plain(int x)
        {
            return x;
        }

        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllEqual(
            Strategy.Integers<int>(), isInOldCode ? special : Plain, isInOldCode ? Plain : special, settings: Settings));

        Assert.Contains("value = 48151623", ex.Message);
    }

    [Fact]
    public async Task ForAllEqual_MethodNames_Work()
    {
        await Property.ForAllEqual(Numbers, Math.Abs, Special, settings: Settings);
    }

    [Fact]
    public async Task ForAllEqual_Cancelled_Stops()
    {
        using CancellationTokenSource source = new();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Property.ForAllEqual(
            Numbers,
            static x => x,
            x =>
            {
                source.Cancel();
                return x + 1;
            },
            cancellationToken: source.Token));
    }

    private static int Special(int x)
    {
        return x == 48151623 ? 0 : x;
    }

    private sealed record Line(string Name, List<int> Amounts);
}