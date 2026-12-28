using System.Collections;

public static class Helpers
{
    public static INumbers Drop(INumbers numbers, int count) => numbers.Skip(count);
}

private static readonly CallChainConfiguration calls = null!;