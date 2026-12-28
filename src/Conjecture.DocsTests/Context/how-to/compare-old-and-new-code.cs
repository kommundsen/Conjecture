public static class OldPrice
{
    public static double WithTax(double price) => price * 1.25;
}

public static class NewPrice
{
    public static double WithTax(double price) => price + (price / 4);
}

public static class OldSort
{
    public static void Sort(int[] numbers) => Array.Sort(numbers);
}

public static class NewSort
{
    public static void Sort(int[] numbers) => numbers.AsSpan().Sort();
}

public static class OldStore
{
    public static string Find(int id) => $"{id}";
}

public static class NewStore
{
    public static Task<string> FindAsync(int id) => Task.FromResult($"{id}");
}

public class OldCache(int capacity)
{
    public int GetOrAdd(int key) => key % capacity;
}

public class NewCache(int capacity)
{
    public int GetOrAdd(int key) => key % capacity;
}
