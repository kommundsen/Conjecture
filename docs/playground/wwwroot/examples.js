export const examples = [
    {
        title: 'Run-length encoding loses data',
        about: 'Encoding stores a text as letters and how often each is repeated. Decoding should give the same text back, whatever the text is.',
        missed: 'Texts such as aaabb pass. It takes a letter that comes back after another one.',
        next: 'Make Encode look at the last run only, and run it again.',
        code: `using System.Text;

public class RunLengthTests
{
    [PropertyTest]
    public bool Decoding_undoes_encoding(string text)
    {
        return Decode(Encode(text)) == text;
    }

    static List<(Rune Letter, int Count)> Encode(string text)
    {
        List<(Rune Letter, int Count)> runs = [];

        // A Rune is a whole character. An emoji takes two chars.
        foreach (Rune letter in text.EnumerateRunes())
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

    static string Decode(List<(Rune Letter, int Count)> runs)
    {
        return string.Concat(runs.SelectMany(run => Enumerable.Repeat(run.Letter, run.Count)));
    }
}
`,
    },
    {
        title: 'Numbers and their edge cases',
        about: 'Three claims about whole numbers. One always holds, one only fails for large numbers, and one is plainly wrong, to show how a long list gets simpler.',
        missed: 'The middle of 2 and 10 is right, like that of most pairs people write down. It takes a sum above 2,147,483,647.',
        next: 'A well-known fix for the middle is low + (high - low) / 2. Try it: is it right for negative numbers too? Then try (int)(((long)low + high) / 2).',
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
        about: 'The total of an order should never be negative. Conjecture makes the orders, from the types of their fields.',
        missed: 'People write down orders with sensible prices, so nobody notices that the type also allows a negative one.',
        next: 'Nothing says that a price can\'t be negative. Put [property: StrategyRange(0, 1000)] before Price, like the range of Quantity, and run it again.',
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
    {
        title: 'Splitting a bill',
        about: 'Whatever the bill and however many people share it, the shares should add up to the bill.',
        missed: 'People like round numbers, and 900 cents for 3 people works out. It takes a bill that leaves cents over.',
        next: 'Fix Split so that somebody pays the cents that are left over, and run it again.',
        code: `public class BillTests
{
    // Besides random values, always tries the ones in [Example].
    [PropertyTest]
    [Example(900, 3)]
    [Example(0, 1)]
    public bool Shares_add_up_to_the_total(
        [StrategyRange(0, 100000)] int totalCents,
        [StrategyRange(1, 10)] int people)
    {
        return Split(totalCents, people).Sum() == totalCents;
    }

    static List<int> Split(int totalCents, int people)
    {
        // Bug: nobody pays the cents that are left over.
        return Enumerable.Repeat(totalCents / people, people).ToList();
    }
}
`,
    },
    {
        title: 'Dates and months',
        about: 'Going some months ahead and the same number back should end on the day where you started.',
        missed: 'Most days pass. It takes one of the last days of a month, and then a shorter month.',
        next: 'Here the claim is wrong, not the code. Start the property with Property.Assume(day.Day <= 28) to skip the end of the month, and run it again.',
        code: `public class SubscriptionTests
{
    static Strategy<DateOnly> Days()
    {
        return Strategy.DateOnlyValues(new(2024, 1, 1), new(2025, 12, 31));
    }

    // Fails near the end of a month: a month after January 31 is February 29.
    [PropertyTest(MaxExamples = 1000)]
    public bool Later_and_back_is_the_same_day(
        [FromMethod(nameof(Days))] DateOnly day,
        [StrategyRange(1, 12)] int months)
    {
        return day.AddMonths(months).AddMonths(-months) == day;
    }
}
`,
    },
    {
        title: 'JSON that loses data',
        about: 'A pin that is written to JSON and read back should be the same pin.',
        missed: 'A pin at (0, 0) passes, because the lost numbers become 0 as well.',
        next: 'The serializer skips the fields of a tuple. Pass new JsonSerializerOptions { IncludeFields = true } to both calls, and run it again.',
        code: `using System.Text.Json;

public record Pin(string Name, (int X, int Y) Position);

public class JsonTests
{
    // Passes for a pin at (0, 0), which is what a hand-written test might use.
    [PropertyTest]
    public bool Pin_survives_json(string name, int x, int y)
    {
        Pin pin = new(name, (x, y));
        string json = JsonSerializer.Serialize(pin);
        return JsonSerializer.Deserialize<Pin>(json) == pin;
    }
}
`,
    },
    {
        title: 'Text that matches a pattern',
        about: 'Sorting version numbers as text should give the same order as sorting them as versions.',
        missed: '1.2 and 1.3 are in the right order as text. It takes a version such as 10.0 next to 2.0.',
        next: 'Compare first.PadLeft(4) with second.PadLeft(4) as text, and run it again.',
        code: `public class VersionTests
{
    [PropertyTest]
    public bool Text_order_is_version_order(
        [StrategyRegex(@"^[1-9][0-9]?\\.[0-9]$")] string first,
        [StrategyRegex(@"^[1-9][0-9]?\\.[0-9]$")] string second)
    {
        // Bug: compares versions as text, so 10.0 comes before 2.0.
        bool textOrder = string.CompareOrdinal(first, second) < 0;
        bool versionOrder = Version.Parse(first) < Version.Parse(second);
        return textOrder == versionOrder;
    }
}
`,
    },
    {
        title: 'Values from your own strategy',
        about: 'Two meetings overlap when they share an hour. Overlap should agree with a slow check of every hour of the day.',
        missed: 'Meetings that overlap partly pass, and so does a short second meeting within a long first one. It only fails the other way around.',
        next: 'Let Overlap return first.Start < second.End && second.Start < first.End, and run it again.',
        code: `public record Meeting(int Start, int End);

public class CalendarTests
{
    // Draws a start first, and then an end that comes after it.
    static Strategy<Meeting> Meetings()
    {
        return Strategy.Compose(context =>
        {
            int start = context.Generate(Strategy.Integers(0, 22));
            int end = context.Generate(Strategy.Integers(start + 1, 23));
            return new Meeting(start, end);
        });
    }

    [PropertyTest]
    public bool Finds_every_overlap(
        [FromMethod(nameof(Meetings))] Meeting first,
        [FromMethod(nameof(Meetings))] Meeting second)
    {
        bool shareAnHour = Enumerable.Range(0, 24).Any(hour => Contains(first, hour) && Contains(second, hour));
        return Overlap(first, second) == shareAnHour;
    }

    static bool Contains(Meeting meeting, int hour)
    {
        return meeting.Start <= hour && hour < meeting.End;
    }

    static bool Overlap(Meeting first, Meeting second)
    {
        // Bug: misses a meeting that lies within the other one.
        return Contains(first, second.Start) || Contains(first, second.End - 1);
    }
}
`,
    },
    {
        title: 'Nested values',
        about: 'Simplifying an expression should never change its result. Conjecture makes expressions within expressions to check it.',
        next: 'Return new Number(0) on the line with the bug, and run it again.',
        code: `public abstract record Expression;
public record Number(int Value) : Expression;
public record Add(Expression Left, Expression Right) : Expression;
public record Multiply(Expression Left, Expression Right) : Expression;

public class SimplifierTests
{
    static Strategy<Expression> Expressions()
    {
        return Strategy.Recursive<Expression>(
            Strategy.Integers(0, 9).Select(value => (Expression)new Number(value)),
            inner => Strategy.OneOf(
                inner,
                Strategy.Tuples(inner, inner).Select(pair => (Expression)new Add(pair.Item1, pair.Item2)),
                Strategy.Tuples(inner, inner).Select(pair => (Expression)new Multiply(pair.Item1, pair.Item2))));
    }

    [PropertyTest]
    public bool Simplifying_keeps_the_result([FromMethod(nameof(Expressions))] Expression expression)
    {
        return Evaluate(Simplify(expression)) == Evaluate(expression);
    }

    static long Evaluate(Expression expression)
    {
        return expression switch
        {
            Number number => number.Value,
            Add add => Evaluate(add.Left) + Evaluate(add.Right),
            Multiply multiply => Evaluate(multiply.Left) * Evaluate(multiply.Right),
            _ => throw new NotSupportedException(),
        };
    }

    static Expression Simplify(Expression expression)
    {
        return expression switch
        {
            Add(Number(0), var right) => Simplify(right),
            Add(var left, Number(0)) => Simplify(left),
            Add(var left, var right) => new Add(Simplify(left), Simplify(right)),
            Multiply(Number(1), var right) => Simplify(right),
            Multiply(Number(0), var right) => Simplify(right), // Bug: should be 0
            Multiply(var left, var right) => new Multiply(Simplify(left), Simplify(right)),
            _ => expression,
        };
    }
}
`,
    },
    {
        title: 'A sequence of commands',
        about: 'This queue should work just like a plain list. Conjecture makes up sequences of commands, and compares the two after each command.',
        missed: 'Adding and removing one or two items works. It takes a queue that is exactly full.',
        next: 'Give the queue one more place than it needs, with new int[Capacity + 1], and run it again.',
        code: `// A queue with a fixed size, which starts again at the front of its array.
public record RingQueue(int[] Items, int Head, int Tail)
{
    // Bug: a full queue looks empty, because head and tail are equal again.
    public int Count => (Tail - Head + Items.Length) % Items.Length;

    public RingQueue Enqueue(int item)
    {
        int[] items = [.. Items];
        items[Tail] = item;
        return new(items, Head, (Tail + 1) % Items.Length);
    }

    public (int Item, RingQueue Queue) Dequeue()
    {
        return (Items[Head], this with { Head = (Head + 1) % Items.Length });
    }
}

public abstract record Command;
public record Enqueue(int Item) : Command;
public record Dequeue : Command;

// Runs each command on the queue and on a list that is easy to trust.
public record QueueState(RingQueue Queue, List<int> Expected);

public class QueueMachine : IStateMachine<QueueState, Command>
{
    const int Capacity = 3;

    public QueueState InitialState()
    {
        return new(new RingQueue(new int[Capacity], 0, 0), []);
    }

    public IEnumerable<Strategy<Command>> Commands(QueueState state)
    {
        if (state.Expected.Count < Capacity)
        {
            yield return Strategy.Integers(0, 9).Select(item => (Command)new Enqueue(item));
        }

        if (state.Expected.Count > 0)
        {
            yield return Strategy.Constant<Command>(new Dequeue());
        }
    }

    public QueueState RunCommand(QueueState state, Command command)
    {
        if (command is Enqueue enqueue)
        {
            return new(state.Queue.Enqueue(enqueue.Item), [.. state.Expected, enqueue.Item]);
        }

        var (item, queue) = state.Queue.Dequeue();
        if (item != state.Expected[0])
        {
            throw new Exception($"Got {item} instead of {state.Expected[0]}.");
        }

        return new(queue, state.Expected[1..]);
    }

    public void Invariant(QueueState state)
    {
        if (state.Queue.Count != state.Expected.Count)
        {
            throw new Exception($"Count is {state.Queue.Count} instead of {state.Expected.Count}.");
        }
    }
}

public class QueueTests
{
    static Strategy<StateMachineRun<QueueState>> Runs()
    {
        return Strategy.StateMachineRuns(new QueueMachine());
    }

    [PropertyTest]
    public void Queue_works_like_a_list([FromMethod(nameof(Runs))] StateMachineRun<QueueState> run)
    {
        // The machine has already checked every step.
    }
}
`,
    },
    {
        title: 'Steering the search',
        about: 'A bridge should never shake too hard. It only does so close to one frequency, and Property.Maximize leads the search there.',
        missed: 'Only 5 of the 50,001 frequencies fail. Even random values rarely hit one of them without help.',
        next: 'Remove the line with Property.Maximize and run it again. It usually passes, although nothing is fixed: a pass is evidence, not proof.',
        code: `public class BridgeTests
{
    // The bridge only shakes hard close to one frequency, which random values rarely hit.
    // Maximize makes later examples look for more shaking. Without that line, this usually passes.
    [PropertyTest(MaxExamples = 2000)]
    public bool Bridge_never_shakes_too_hard([StrategyRange(0, 50000)] int frequency)
    {
        double shaking = Shaking(frequency);
        Property.Maximize(shaking);
        return shaking < 99.8;
    }

    static double Shaking(int frequency)
    {
        return 100 - Math.Abs(frequency - 37000) / 10.0;
    }
}
`,
    },
];

export const threadExamples = [
    {
        title: 'Two threads and one counter',
        about: 'Two threads add to the same counter. No addition should get lost.',
        missed: 'With only a few additions, one thread is usually done before the other starts, and nothing gets lost.',
        next: 'Replace count++ with Interlocked.Increment(ref count), and run it again.',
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
    {
        title: 'Random commands on two threads',
        about: 'Two threads use the same stock. Their answers should be possible when the commands run one at a time, in some order.',
        missed: 'A test with one thread always passes, because every answer is right when the commands run one at a time.',
        next: 'Put the code of TryReserve inside lock (this) { }, and run it again.',
        code: `public class Stock(int count)
{
    public int Count => count;

    public bool TryReserve(int amount)
    {
        // Bug: both threads can see the last item before one of them takes it.
        if (count < amount)
        {
            return false;
        }

        count -= amount;
        return true;
    }
}

[GenerateStrategy]
public abstract partial record StockCommand;

[GenerateStrategy]
public sealed partial record Reserve([property: StrategyRange(1, 5)] int Amount) : StockCommand;

[GenerateStrategy]
public sealed partial record ReadCount : StockCommand;

public class StockTests
{
    // Nobody writes down the right answers. The test fails when no order
    // of the commands gives the same answers one at a time.
    [Fact]
    public async Task Stock_is_thread_safe()
    {
        await Property.ForAllParallel(
            () => new Stock(5),
            Strategy.For<StockCommand>(),
            (stock, command) => command switch
            {
                Reserve reserve => stock.TryReserve(reserve.Amount),
                _ => stock.Count,
            });
    }
}
`,
    },
];
