// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests;

public class PropertyForAllSizesTests(ITestOutputHelper output)
{
    private static readonly Strategy<int> Numbers = Strategy.Integers<int>();

    [Fact]
    public async Task LinearMethod_Passes()
    {
        await Property.ForAllSizes(Numbers, numbers => numbers.ToHashSet());
    }

    [Fact]
    public async Task QuadraticMethod_FailsWithSizesAndSeed()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(Numbers, RemoveDuplicates, settings: new() { Seed = 42 }));

        output.WriteLine(exception.Message);
        Assert.StartsWith("The time grows too fast: about quadratic, but Growth.Linear is allowed.", exception.Message);
        // Which input goes over the limit first differs between machines.
        Assert.Contains("Input: ", exception.Message);
        Assert.EndsWith("Reproduce with: new ConjectureSettings { Seed = 0x2A }", exception.Message);
    }

    [Fact]
    public async Task ItemThatIsSlowWhenRepeated_IsShown()
    {
        var characters = Strategy.Integers<int>(' ', '~').Select(c => (char)c);

        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(characters, CountSpaces, settings: new() { Seed = 1 }));

        output.WriteLine(exception.Message);
        Assert.Contains("Input: ' ' repeated", exception.Message);
    }

    [Fact]
    public async Task OrderThatIsSlow_IsShownWithASample()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(Strategy.Integers<int>(1, int.MaxValue), CompareWithSmaller, settings: new() { Seed = 1 }));

        output.WriteLine(exception.Message);
        Assert.Matches(@"Input: sorted items, such as \d+(, \d+){7}\r?\n", exception.Message);
    }

    [Fact]
    public async Task QuadraticMethod_PassesWhenAllowed()
    {
        await Property.ForAllSizes(Numbers, RemoveDuplicates, Growth.Quadratic);
    }

    [Fact]
    public async Task ExponentialRegex_FailsWithoutHelp()
    {
        System.Text.RegularExpressions.Regex regex = new("^(a+)+$");

        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(Strategy.ElementOf(['a', 'b', '1']), text => regex.IsMatch(new(text)), Growth.Quadratic));

        output.WriteLine(exception.Message);
        Assert.Contains("exponential", exception.Message);
    }

    [Fact]
    public async Task MethodThatThrows_FailsWithTheException()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(Numbers, _ => throw new FormatException("No.")));

        output.WriteLine(exception.Message);
        Assert.IsType<FormatException>(exception.InnerException);
        Assert.Contains("threw an exception with 12 items", exception.Message);
    }

    [Fact]
    public void WrongArguments_ThrowAtOnce()
    {
        Assert.Throws<ArgumentNullException>(() => { _ = Property.ForAllSizes(null!, (int[] _) => { }); });
        Assert.Throws<ArgumentNullException>(() => { _ = Property.ForAllSizes(Numbers, null!); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = Property.ForAllSizes(Numbers, _ => { }, (Growth)7); });
        Assert.Throws<ArgumentException>(() => { _ = Property.ForAllSizes(Numbers, async _ => await Task.Yield()); });
    }

    [Fact]
    public async Task CancelledToken_Stops()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Property.ForAllSizes(Numbers, _ => { }, cancellationToken: new(canceled: true)));
    }

    /// <summary>Looks at the rest of a row of spaces again for each space in it.</summary>
    private static void CountSpaces(char[] text)
    {
        var steps = 0;
        for (var i = 0; i < text.Length; i++)
        {
            for (var j = i; j < text.Length && text[j] == ' '; j++)
            {
                steps++;
            }
        }

        GC.KeepAlive(steps);
    }

    /// <summary>Goes back over all smaller numbers right before each one.</summary>
    private static void CompareWithSmaller(int[] numbers)
    {
        var steps = 0;
        for (var i = 0; i < numbers.Length; i++)
        {
            for (var j = i - 1; j >= 0 && numbers[j] < numbers[i]; j--)
            {
                steps++;
            }
        }

        GC.KeepAlive(steps);
    }

    private static void RemoveDuplicates(int[] numbers)
    {
        List<int> unique = [];
        foreach (var number in numbers)
        {
            if (!unique.Contains(number))
            {
                unique.Add(number);
            }
        }
    }
}