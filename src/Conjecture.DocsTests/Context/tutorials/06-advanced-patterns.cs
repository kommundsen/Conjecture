using System.Text.Json;

public static class MySort
{
    public static List<int> Sort(List<int> items) => items;
}

public record MyType(int Value);

public record Order(string Id, decimal Total);

private readonly HttpClient _client = new();

private static string Normalize(string input) => input;
