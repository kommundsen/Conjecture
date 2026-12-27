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
        Assert.Contains("System.FormatException: No.", exception.Message);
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