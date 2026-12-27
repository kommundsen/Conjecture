public class Stock(int left)
{
    public int Left => left;

    public bool TryReserve(int amount) => amount <= left;
}

public static class Warehouse
{
    public static List<List<int>> Ship(List<List<int>> orders) => orders;
}
