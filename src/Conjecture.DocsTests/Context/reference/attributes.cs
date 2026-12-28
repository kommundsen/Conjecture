public record Line(string Product, int Quantity, decimal Price);

public record Order(string Id, List<Line> Items)
{
    public decimal Total => Items.Sum(x => x.Quantity * x.Price);
}

private readonly HttpClient _client = new();
