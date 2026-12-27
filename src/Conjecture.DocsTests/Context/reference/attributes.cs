[GenerateStrategy]
public partial record Line(string Product, int Quantity, decimal Price);

[GenerateStrategy]
public partial record Order(string Id, List<Line> Items)
{
    public decimal Total => Items.Sum(x => x.Quantity * x.Price);
}

private readonly HttpClient _client = new();
