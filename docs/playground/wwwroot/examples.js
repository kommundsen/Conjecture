export const examples = [
    {
        title: 'Run-length encoding loses data',
        code: `public class RunLengthTests
{
    [PropertyTest]
    public bool Decoding_undoes_encoding(string text)
    {
        return Decode(Encode(text)) == text;
    }

    static List<(char Letter, int Count)> Encode(string text)
    {
        List<(char Letter, int Count)> runs = [];
        foreach (char letter in text)
        {
            // Bug: looks for the letter in all runs, not only the last one.
            int index = runs.FindIndex(run => run.Letter == letter);
            if (index >= 0)
            {
                runs[index] = (letter, runs[index].Count + 1);
            }
            else
            {
                runs.Add((letter, 1));
            }
        }

        return runs;
    }

    static string Decode(List<(char Letter, int Count)> runs)
    {
        return string.Concat(runs.Select(run => new string(run.Letter, run.Count)));
    }
}
`,
    },
    {
        title: 'Numbers and their edge cases',
        code: `public class NumberTests
{
    [PropertyTest]
    public bool Addition_is_commutative(int a, int b)
    {
        return a + b == b + a;
    }

    [PropertyTest]
    public bool Middle_is_between(int low, int high)
    {
        Property.Assume(low <= high);
        int middle = (low + high) / 2;
        return low <= middle && middle <= high;
    }

    [PropertyTest]
    public bool Sum_is_small(List<int> numbers)
    {
        return numbers.Sum(number => (long)number) < 1000;
    }
}
`,
    },
    {
        title: 'Your own types',
        code: `[GenerateStrategy]
public partial record Order(string Customer, [property: StrategyRange(1, 100)] int Quantity, decimal Price);

public class OrderTests
{
    [PropertyTest]
    public bool Total_is_never_negative(Order order)
    {
        return order.Quantity * order.Price >= 0;
    }
}
`,
    },
];

export const threadExamples = [
    {
        title: 'Two threads and one counter',
        code: `public class CounterTests
{
    // Two threads add to the same counter. Fails when an update gets lost.
    [PropertyTest(MaxExamples = 50)]
    public bool No_update_is_lost(
        [StrategyRange(1, 100000)] int first,
        [StrategyRange(1, 100000)] int second)
    {
        int count = 0;
        Thread one = new(() => Add(first));
        Thread two = new(() => Add(second));
        one.Start();
        two.Start();
        one.Join();
        two.Join();
        return count == first + second;

        void Add(int times)
        {
            for (int i = 0; i < times; i++)
            {
                count++; // Bug: use Interlocked.Increment(ref count)
            }
        }
    }
}
`,
    },
];
