using System.Text.Json;

public static class MySort
{
    public static List<int> Sort(List<int> items) => items;
}

[GenerateStrategy]
public partial record MyType(int Value);

[GenerateStrategy]
public partial record Order(string Id, decimal Total);

private readonly HttpClient _client = new();

private static string Normalize(string input) => input;
