# How to test authorization policies

A mistake in an authorization policy usually lets too many people in, and tests with one admin and one user don't notice. Generate users with any mix of claims, and compare the policy with a rule that is easy to check.

```csharp
public static class Policies
{
    public const string ApprovePayments = nameof(ApprovePayments);

    public static void Add(AuthorizationOptions options)
    {
        options.AddPolicy(ApprovePayments, policy => policy
            .RequireAuthenticatedUser()
            .RequireRole("manager", "finance")
            .RequireClaim("mfa", "true"));
    }
}
```

## Generate users

Use the values that your policies look at, and values that come close to them:

```csharp
public static class Users
{
    public static Strategy<Claim> Claims { get; } = Strategy.OneOf(
        Strategy.ElementOf(["manager", "finance", "Manager", "guest"]).Select(role => new Claim(ClaimTypes.Role, role)),
        Strategy.ElementOf(["true", "false", ""]).Select(value => new Claim("mfa", value)));

    public static Strategy<ClaimsPrincipal> Any { get; } = Strategy.Compose(context =>
    {
        var claims = context.Generate(Strategy.Lists(Claims, maxSize: 5));
        var isAuthenticated = context.Generate(Strategy.Booleans());
        return new ClaimsPrincipal(new ClaimsIdentity(claims, isAuthenticated ? "test" : null));
    });
}
```

## Compare the policy with the rule

```csharp
public class ApprovePaymentsTests
{
    [Fact]
    public async Task ApprovePayments_NeedsTheRoleAndMfa()
    {
        await using var provider = new ServiceCollection()
            .AddLogging()
            .AddAuthorization(Policies.Add)
            .BuildServiceProvider();
        var service = provider.GetRequiredService<IAuthorizationService>();

        await Property.ForAll(Users.Any, async user =>
        {
            var result = await service.AuthorizeAsync(user, Policies.ApprovePayments);

            var expected = user.Identity!.IsAuthenticated
                && user.Claims.Any(claim => claim.Type == ClaimTypes.Role && claim.Value is "manager" or "finance")
                && user.HasClaim("mfa", "true");
            Assert.Equal(expected, result.Succeeded);
        });
    }
}
```

When the policy lets in the wrong user, Conjecture shrinks to the one with the fewest claims, which usually points at the mistake.

To see the claims in the failure message, register a formatter once, for example in a module initializer:

```csharp
public sealed class UserFormatter : IValueFormatter<ClaimsPrincipal>
{
    [ModuleInitializer]
    internal static void Register()
    {
        FormatterRegistry.Register(new UserFormatter());
    }

    public string Format(ClaimsPrincipal user)
    {
        return $"authenticated: {user.Identity!.IsAuthenticated}, claims: [{string.Join(", ", user.Claims)}]";
    }
}
```

## Test that more rights never take access away

If a user may do something, the same user with one more role should too:

```csharp
public class MoreRightsTests
{
    [Fact]
    public async Task ApprovePayments_ExtraClaim_KeepsAccess()
    {
        await using var provider = new ServiceCollection()
            .AddLogging()
            .AddAuthorization(Policies.Add)
            .BuildServiceProvider();
        var service = provider.GetRequiredService<IAuthorizationService>();
        var userAndClaim = Strategy.Compose(context => (User: context.Generate(Users.Any), Extra: context.Generate(Users.Claims)));

        await Property.ForAll(userAndClaim, async x =>
        {
            var before = await service.AuthorizeAsync(x.User, Policies.ApprovePayments);
            var identity = (ClaimsIdentity)x.User.Identity!;
            ClaimsPrincipal richer = new(new ClaimsIdentity([.. identity.Claims, x.Extra], identity.AuthenticationType));
            var after = await service.AuthorizeAsync(richer, Policies.ApprovePayments);

            Assert.True(!before.Succeeded || after.Succeeded);
        });
    }
}
```

Leave this test out for policies that forbid something, such as "not when suspended".
