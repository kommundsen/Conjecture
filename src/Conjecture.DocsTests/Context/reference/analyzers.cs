public record MyCustomType;

public class MyCustomTypeStrategy : IStrategyProvider<MyCustomType>
{
    public Strategy<MyCustomType> Create() => Strategy.Constant(new MyCustomType());
}

public class GuidStrategy : IStrategyProvider<Guid>
{
    public Strategy<Guid> Create() => Strategy.Guids();
}

public class PositiveInts : IStrategyProvider<int>
{
    public Strategy<int> Create() => Strategy.Integers<int>(1, int.MaxValue);
}

public static class Person
{
    public static bool IsValidAge(int age) => age >= 0;
}

private readonly HttpClient _client = new();

private static readonly Strategy<int> strategy = Strategy.Integers<int>();

private static readonly Action<int> assertion = _ => { };
