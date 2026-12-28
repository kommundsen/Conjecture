public record Order(Guid Id, string Customer, decimal Total);

public record Payment(decimal Amount);

public record ShopState;

public class ShopMachine : IStateMachine<ShopState, int>
{
    public ShopState InitialState() => new();

    public IEnumerable<Strategy<int>> Commands(ShopState state) => [];

    public ShopState RunCommand(ShopState state, int command) => state;

    public void Invariant(ShopState state) { }
}
