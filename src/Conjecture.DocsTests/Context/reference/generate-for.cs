using System.Text.Json;

public record Order(string Customer, decimal Total);

public interface IShape;

public record Circle : IShape;

public record Rectangle : IShape;
