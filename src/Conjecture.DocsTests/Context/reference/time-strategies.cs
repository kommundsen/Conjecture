using Microsoft.Extensions.Time.Testing;

public record Token(bool IsValid);

public class TokenService(TimeProvider clock)
{
    public Token Token { get; private set; } = new(true);

    public void RefreshIfNeeded() => Token = new(clock.GetUtcNow() > default(DateTimeOffset));
}
