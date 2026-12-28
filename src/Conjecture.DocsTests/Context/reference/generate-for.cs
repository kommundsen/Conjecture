using System.Text.Json;

[GenerateStrategy]
public partial record Order(string Customer, decimal Total);

public interface IShape;

[GenerateStrategy]
public partial record Circle : IShape;

[GenerateStrategy]
public partial record Rectangle : IShape;
