public class CartClient
{
    public Task ClearAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task AddAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task RemoveAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<int> CountAsync(CancellationToken cancellationToken) => Task.FromResult(0);
}

private readonly CartClient client = new();
