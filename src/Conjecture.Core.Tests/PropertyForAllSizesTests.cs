// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

using Conjecture.Internal;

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
            () => Property.ForAllSizes(Numbers, RemoveDuplicates, options: new() { Seed = 42 }));

        output.WriteLine(exception.Message);
        Assert.StartsWith("The time grows too fast: about quadratic, but Growth.Linear is allowed.", exception.Message);
        // Which input goes over the limit first differs between machines.
        Assert.Contains("Input: ", exception.Message);
        Assert.EndsWith("Reproduce with: new GrowthOptions { Seed = 0x2A }", exception.Message);
    }

    [Fact]
    public async Task ItemThatIsSlowWhenRepeated_IsShown()
    {
        var characters = Strategy.Integers<int>(' ', '~').Select(c => (char)c);

        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(characters, CountSpaces, options: new() { Seed = 1 }));

        output.WriteLine(exception.Message);
        Assert.Contains("Input: ' ' repeated", exception.Message);
    }

    [Fact]
    public async Task OrderThatIsSlow_IsShownWithASample()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(Strategy.Integers<int>(1, int.MaxValue), CompareWithSmaller, options: new() { Seed = 1 }));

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

    // Four characters in a row that the strategy would almost never give together.
    [Fact]
    public async Task RegexThatIsSlowAfterItsStart_IsFoundWithTheTextInItsPattern()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(Strategy.Chars(), text => Comments.Remove(new(text)), options: new() { Seed = 1 }));

        output.WriteLine(exception.Message);
        Assert.Contains("Input: ['<', '!', '-', '-'", exception.Message);
    }

    [Fact]
    public async Task PieceOfTextThatIsSlowWhenRepeated_IsShown()
    {
        var pieces = Strategy.ElementOf(["one", "two", "[", "]", "\n", ", ", ".", "3"]);

        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(pieces, text => CountSame(text, "["), options: new() { Seed = 1 }));

        output.WriteLine(exception.Message);
        Assert.Contains("Input: \"[\" repeated", exception.Message);
    }

    // A long run of spaces is only slow after a "z", which sorting never puts right before them.
    [Fact]
    public async Task PieceOfTextThatIsSlowBetweenOthers_IsShown()
    {
        var pieces = Strategy.ElementOf(["a", "b", " ", "z"]);

        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(pieces, text => TrimAndFindSpacesAfterZ(string.Concat(text)), options: new() { Seed = 1 }));

        output.WriteLine(exception.Message);
        Assert.Contains(", then [\" \"] repeated, then [", exception.Message);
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
    public async Task Tree_FastMethod_Passes()
    {
        await Property.ForAllSizes(Numbers, SearchTree.From, tree => tree.Count(), options: new() { AllowDeepCalls = true });
    }

    [Fact]
    public async Task Tree_MethodThatIsSlowWhenDeep_FailsWithSortedItems()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(Numbers, SearchTree.From, tree => tree.ToText(), options: new() { Seed = 1 }));

        output.WriteLine(exception.Message);
        Assert.Matches("Input: (sorted items|items sorted backwards), such as ", exception.Message);
        Assert.EndsWith("Reproduce with: new GrowthOptions { Seed = 0x1 }", exception.Message);
    }

    [Fact]
    public async Task TreeOfAGivenSize_FastMethod_Passes()
    {
        await Property.ForAllSizes(SearchTree.Balanced, tree => tree.ToText());
    }

    // Calls itself 65,536 times, which overflows a normal stack.
    [Fact]
    public async Task TreeOfAGivenSize_FastMethodThatCallsItself_PassesWhenAllowed()
    {
        await Property.ForAllSizes(SearchTree.Deep, tree => tree.Count(), options: new() { AllowDeepCalls = true });
    }

    [Fact]
    public async Task MethodThatCallsItselfForEachItem_FailsWithTheInput()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(Strategy.Chars(), text => Lists.CountLevels(new(text)), options: new() { Seed = 1 }));

        output.WriteLine(exception.Message);
        Assert.StartsWith("A larger input ends the process with a stack overflow, ", exception.Message);
        Assert.Contains("AllowDeepCalls = true", exception.Message);
        Assert.Contains("'['", exception.Message);
        Assert.EndsWith("Reproduce with: new GrowthOptions { Seed = 0x1 }", exception.Message);
    }

    [Fact]
    public async Task MethodThatLimitsItsDepth_Passes()
    {
        await Property.ForAllSizes(Strategy.Chars(), text => Lists.CountLevels(new(text), mostLevels: 1_000));
    }

    [Fact]
    public async Task TreeOfAGivenSize_MethodThatCallsItself_FailsWithoutInputAndSeed()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(SearchTree.Deep, tree => tree.Count()));

        output.WriteLine(exception.Message);
        Assert.StartsWith("A larger input ends the process with a stack overflow, ", exception.Message);
        Assert.EndsWith("AllowDeepCalls = true }.", exception.Message);
    }

    [Fact]
    public async Task TreeOfAGivenSize_SlowMethod_FailsWithoutInputAndSeed()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(SearchTree.Deep, tree => tree.ToText()));

        output.WriteLine(exception.Message);
        Assert.StartsWith("The time grows too fast: about quadratic, but Growth.Linear is allowed.", exception.Message);
        Assert.EndsWith(" times as long.", exception.Message);
    }

    [Fact]
    public async Task TreeOfAGivenSize_SlowMethod_PassesWhenAllowed()
    {
        await Property.ForAllSizes(SearchTree.Deep, tree => tree.ToText(), Growth.Quadratic, options: new() { AllowDeepCalls = true });
    }

    // A large tree like this doesn't fit in the cache of the processor. Each item takes 15 times longer then, but no more in a larger one.
    [Fact]
    public async Task TreeThatIsSpreadOutInMemory_FastMethod_Passes()
    {
        await Property.ForAllSizes(
            size =>
            {
                List<int>[] nodes = [.. Enumerable.Range(0, size).Select(_ => new List<int>())];
                for (var i = 1; i < size; i++)
                {
                    nodes[Math.Max(0, i - 1000)].Add(i);
                }

                return nodes;
            },
            nodes => GC.KeepAlive(CountFrom(0, nodes)));

        static int CountFrom(int index, List<int>[] nodes)
        {
            return 1 + nodes[index].Sum(next => CountFrom(next, nodes));
        }
    }

    [Fact]
    public async Task MethodThatChangesItsInput_GetsANewOneEachTime()
    {
        await Property.ForAllSizes(
            size => new Queue<int>(Enumerable.Range(0, size)),
            queue =>
            {
                Assert.NotEmpty(queue);
                queue.Clear();
            });
    }

    [Fact]
    public async Task TimeOfCreate_DoesNotCount()
    {
        await Property.ForAllSizes(
            size =>
            {
                int[] numbers = [.. Enumerable.Range(0, size)];
                RemoveDuplicates(numbers);
                return numbers;
            },
            numbers => numbers.ToHashSet());
    }

    [Fact]
    public async Task CreateThatThrows_FailsWithTheException()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(int (_) => throw new FormatException("No."), _ => { }));

        output.WriteLine(exception.Message);
        Assert.IsType<FormatException>(exception.InnerException);
        Assert.Equal("create threw an exception with 12 items, so the time can't be measured.", exception.Message);
    }

    [Fact]
    public void WrongArguments_ThrowAtOnce()
    {
        Assert.Throws<ArgumentNullException>(() => { _ = Property.ForAllSizes((Strategy<int>)null!, _ => { }); });
        Assert.Throws<ArgumentNullException>(() => { _ = Property.ForAllSizes(Numbers, null!); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = Property.ForAllSizes(Numbers, _ => { }, (Growth)7); });
        Assert.Throws<ArgumentException>(() => { _ = Property.ForAllSizes(Numbers, async _ => await Task.Yield()); });
        Assert.Throws<ArgumentNullException>(() => { _ = Property.ForAllSizes(Numbers, (Func<int[], string>)null!, _ => { }); });
        Assert.Throws<ArgumentNullException>(() => { _ = Property.ForAllSizes(Numbers, SearchTree.From, null!); });
        Assert.Throws<ArgumentException>(() => { _ = Property.ForAllSizes(Numbers, SearchTree.From, async _ => await Task.Yield()); });
        Assert.Throws<ArgumentNullException>(() => { _ = Property.ForAllSizes((Func<int, string>)null!, _ => { }); });
        Assert.Throws<ArgumentNullException>(() => { _ = Property.ForAllSizes(SearchTree.Deep, null!); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = Property.ForAllSizes(SearchTree.Deep, _ => { }, (Growth)7); });
    }

    [Fact]
    public async Task OptionsForRandomItems_ThrowWhenTheTestMakesTheInput()
    {
        await Property.ForAllSizes(static size => size, static _ => { }, options: new());
        Assert.Throws<ArgumentException>(() => { _ = Property.ForAllSizes(SearchTree.Deep, _ => { }, options: new() { Seed = 1 }); });
        Assert.Throws<ArgumentException>(() => { _ = Property.ForAllSizes(SearchTree.Deep, _ => { }, options: new() { UseCodeConstants = false }); });
    }

    // Without a limit, 65,536 items would fill 1 GB of the stack and end the process.
    [Fact]
    public async Task MethodThatNeedsMuchOfTheStackForEachItem_FailsWithoutACrash()
    {
        Assert.SkipUnless(StackDepth.IsSupported, "This system can't tell.");

        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(static size => size, static size => FillStack(size)));

        output.WriteLine(exception.Message);
        Assert.StartsWith("A larger input ends the process with a stack overflow, ", exception.Message);
        await Property.ForAllSizes(static size => size, static size => FillStack(size), options: new() { AllowDeepCalls = true });
    }

    [Fact]
    public async Task MethodThatStopsWhenTheStackIsAlmostFull_PassesWhenTheTestCatchesTheException()
    {
        await Property.ForAllSizes(
            static size => size,
            static size =>
            {
                try
                {
                    CallItselfCarefully(size);
                }
                catch (InsufficientExecutionStackException)
                {
                }
            });
    }

    [Fact]
    public async Task CancelledToken_Stops()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Property.ForAllSizes(Numbers, _ => { }, cancellationToken: new(canceled: true)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Property.ForAllSizes(SearchTree.Deep, _ => { }, cancellationToken: new(canceled: true)));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int FillStack(int times)
    {
        Span<byte> bytes = stackalloc byte[16 * 1024];
        bytes[times % bytes.Length] = 1;
        return times == 0 ? 0 : FillStack(times - 1) + bytes[^1];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int CallItselfCarefully(int times)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        return times == 0 ? 0 : CallItselfCarefully(times - 1) + 1;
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

    /// <summary>Looks at the rest of a row of <paramref name="slow"/> again for each one in it.</summary>
    private static void CountSame(string[] pieces, string slow)
    {
        var steps = 0;
        for (var i = 0; i < pieces.Length; i++)
        {
            for (var j = i; j < pieces.Length && pieces[j] == slow; j++)
            {
                steps++;
            }
        }

        GC.KeepAlive(steps);
    }

    /// <summary>Counts the rest of a run of spaces again for each space in it, if a "z" is before the run.</summary>
    private static void TrimAndFindSpacesAfterZ(string text)
    {
        text = text.Trim();
        var steps = 0;
        for (var i = 1; i < text.Length; i++)
        {
            if (text[i] != ' ' || text[i - 1] != 'z')
            {
                continue;
            }

            for (var start = i; text[start] == ' '; start++)
            {
                for (var j = start; text[j] == ' '; j++)
                {
                    steps++;
                }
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

    /// <summary>A search tree that doesn't keep itself balanced, so sorted numbers give a deep one.</summary>
    private sealed class SearchTree(int value)
    {
        private readonly int value = value;
        private SearchTree? left;
        private SearchTree? right;

        internal static SearchTree From(int[] numbers)
        {
            SearchTree root = new(numbers[0]);
            foreach (var number in numbers.Skip(1))
            {
                root.Add(number);
            }

            return root;
        }

        /// <summary>Each node has only one below it.</summary>
        internal static SearchTree Deep(int size)
        {
            SearchTree root = new(size);
            for (var i = size - 1; i > 0; i--)
            {
                root = new(i) { right = root };
            }

            return root;
        }

        internal static SearchTree Balanced(int size)
        {
            return Between(1, size)!;
        }

        internal int Count()
        {
            return 1 + (left?.Count() ?? 0) + (right?.Count() ?? 0);
        }

        /// <summary>Copies the text of a node again for each node above it, which is only slow in a deep tree.</summary>
        internal string ToText()
        {
            return $"({left?.ToText()} {value} {right?.ToText()})";
        }

        private static SearchTree? Between(int first, int last)
        {
            var middle = first + ((last - first) / 2);
            return first > last ? null : new(middle) { left = Between(first, middle - 1), right = Between(middle + 1, last) };
        }

        private void Add(int number)
        {
            var node = this;
            while (number != node.value)
            {
                ref var next = ref number < node.value ? ref node.left : ref node.right;
                if (next is null)
                {
                    next = new(number);
                    return;
                }

                node = next;
            }
        }
    }
}

/// <summary>Not in the test class, because constants there don't count as code under test.</summary>
/// <summary>Reads text such as <c>[[][]]</c>.</summary>
file static class Lists
{
    internal static int CountLevels(string text, int mostLevels = int.MaxValue)
    {
        var position = 0;
        var most = 0;
        while (position < text.Length)
        {
            most = Math.Max(most, Read(text, ref position, mostLevels));
        }

        return most;
    }

    private static int Read(string text, ref int position, int levelsLeft)
    {
        if (text[position++] != '[' || levelsLeft == 0)
        {
            return 0;
        }

        var most = 0;
        while (position < text.Length && text[position] != ']')
        {
            most = Math.Max(most, Read(text, ref position, levelsLeft - 1));
        }

        position++;
        return most + 1;
    }
}

file static class Comments
{
    internal static string Remove(string text)
    {
        return System.Text.RegularExpressions.Regex.Replace(text, "<!--.*?-->", "");
    }
}