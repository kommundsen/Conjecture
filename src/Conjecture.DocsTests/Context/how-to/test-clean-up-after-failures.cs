public interface IPriceApi
{
    Task<decimal> Get(int id);
}

public class FakePriceApi : IPriceApi
{
    public Task<decimal> Get(int id) => Task.FromResult(1m);
}

public class PriceService(IPriceApi api)
{
    public Task<decimal> GetPrice(int id) => api.Get(id);
}

public interface IBank
{
    Task Pay(decimal amount);
}

public class FakeBank : IBank
{
    public List<decimal> Payments { get; } = [];

    public Task Pay(decimal amount) => Task.CompletedTask;
}

public class PaymentService(IBank bank)
{
    public Task Pay(decimal amount) => bank.Pay(amount);
}
