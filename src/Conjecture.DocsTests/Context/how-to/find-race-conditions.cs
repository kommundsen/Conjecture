[GenerateStrategy]
public abstract partial record CartCommand;

[GenerateStrategy]
public sealed partial record AddItem(int Id) : CartCommand;

[GenerateStrategy]
public sealed partial record CountItems : CartCommand;

public class CartClient
{
    public Task ClearAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<int> AddAsync(int id, CancellationToken cancellationToken) => Task.FromResult(0);

    public Task<int> CountAsync(CancellationToken cancellationToken) => Task.FromResult(0);
}

private readonly CartClient client = new();
