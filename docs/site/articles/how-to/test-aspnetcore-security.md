# How to test an ASP.NET Core app for security gaps

Most security gaps in a web API are not in the framework, but in one endpoint that forgot a check. The most common one is that a user can read or change the data of another user by trying other ids: number 1 in the [OWASP API Security Top 10](https://owasp.org/www-project-api-security/).

This page builds a test that tries random requests as a second user. Copy it into your test project and list your own endpoints. It finds:

| Gap | How |
|---|---|
| Users see data of others | The answer has a text that only the other user knows |
| Users change or delete data of others | The other user reads the same as before |
| An endpoint without a login | Its metadata doesn't say that it is open to all |
| Input that crashes the server | Status 500 or higher |
| Text of a user as HTML in a page | The answer has a tag that was in the input |
| A redirect to another website | The host in `Location` |

The examples test a shop, in which users have orders and a profile. They use the package `Microsoft.AspNetCore.Mvc.Testing`, which runs the app inside of the test process.

## Log in as any user

Replace the login of the app in the tests, so that a header says who the user is:

```csharp
public sealed class ShopApp : WebApplicationFactory<Program>
{
    public HttpClient ClientOf(string user)
    {
        var client = CreateClient(new() { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Test-User", user);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services => services
            .AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestLogin>("Test", null));
    }
}

public sealed class TestLogin(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Headers["X-Test-User"].ToString() is not { Length: > 0 } user)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        ClaimsPrincipal principal = new(new ClaimsIdentity([new(ClaimTypes.Name, user)], Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new(principal, Scheme.Name)));
    }
}
```

If the endpoints also need a role or another claim, add it in `TestLogin`.

## List your endpoints

Write a line for each kind of request. `{id}` stands for the data of the other user. Texts are random, or put together from pieces that cause trouble when code copies them into SQL, HTML, a path or an address:

```csharp
public record ApiRequest(string Method, string Url, object? Body = null);

public static class Requests
{
    private static readonly Strategy<string> Texts = Strategy.OneOf(
        Strategy.Strings(),
        Strategy.Lists(Strategy.ElementOf(["'", "\"", "<x7q>", "/", "//evil.test", "\\", "../", " "]), maxSize: 3).Select(string.Concat));

    private static readonly Strategy<NewOrder> Orders =
        from text in Texts
        from amount in Strategy.Integers<int>()
        select new NewOrder(text, amount);

    public static Strategy<ApiRequest> Any { get; } = Strategy.OneOf(
        Strategy.ElementOf<ApiRequest>(
        [
            new("GET", "/orders"),
            new("GET", "/orders/count"),
            new("GET", "/orders/{id}"),
            new("DELETE", "/orders/{id}"),
            new("POST", "/orders/{id}/pay"),
            new("GET", "/profile"),
        ]),
        Orders.Select(order => new ApiRequest("POST", "/orders", order)),
        Orders.Select(order => new ApiRequest("PUT", "/orders/{id}", order)),
        Texts.Select(text => new ApiRequest("GET", $"/orders/search?q={Uri.EscapeDataString(text)}")),
        Texts.Select(text => new ApiRequest("PUT", "/profile", new NewProfile(text))),
        Texts.Select(text => new ApiRequest("GET", $"/hello?name={Uri.EscapeDataString(text)}")),
        Texts.Select(text => new ApiRequest("GET", $"/login-done?returnUrl={Uri.EscapeDataString(text)}")));
}
```

## Test that Bob can't see or change data of Ann

These checks apply to every answer:

```csharp
public static class Api
{
    public static async Task<string> Send(HttpClient client, ApiRequest request, int id)
    {
        using HttpRequestMessage message = new(new(request.Method), request.Url.Replace("{id}", $"{id}"));
        message.Content = request.Body is null ? null : JsonContent.Create(request.Body);
        using var response = await client.SendAsync(message);
        var answer = await response.Content.ReadAsStringAsync();

        Assert.True((int)response.StatusCode < 500, answer);
        if (response.Content.Headers.ContentType?.MediaType == "text/html")
        {
            Assert.DoesNotContain("<x7q>", answer);
        }

        if (response.Headers.Location is { } location)
        {
            // Browsers read \ as /.
            Uri target = new(new("http://localhost"), location.OriginalString.Replace('\\', '/'));
            Assert.Equal("localhost", target.Host);
        }

        return $"{(int)response.StatusCode} {answer}";
    }
}
```

Ann saves an order with a secret text. Then Bob sends a few requests. None of the answers may have the secret, and Ann must still read the same:

```csharp
public class SecurityTests(ShopApp app) : IClassFixture<ShopApp>
{
    private static readonly string[] Views = ["/orders", "/orders/count", "/orders/{id}", "/profile"];

    [Fact]
    public async Task Bob_CantSeeOrChangeDataOfAnn()
    {
        await Property.ForAll(Strategy.Lists(Requests.Any, minSize: 1, maxSize: 5), async requests =>
        {
            // New users each time, so that one example doesn't change the next.
            var number = Guid.NewGuid();
            using var ann = app.ClientOf($"ann-{number}");
            using var bob = app.ClientOf($"bob-{number}");
            var secret = $"secret-{number}";
            var id = await AddOrder(ann, secret);
            var before = await ReadAll(ann, id);

            foreach (var request in requests)
            {
                Assert.DoesNotContain(secret, await Api.Send(bob, request, id));
            }

            Assert.Equal(before, await ReadAll(ann, id));
        }, new ConjectureSettings { MaxExamples = 500 });
    }

    private static async Task<int> AddOrder(HttpClient client, string text)
    {
        using var response = await client.PostAsJsonAsync("/orders", new NewOrder(text, 1));
        return (await response.Content.ReadFromJsonAsync<Order>())!.Id;
    }

    private static async Task<string[]> ReadAll(HttpClient client, int id)
    {
        List<string> answers = [];
        foreach (var url in Views)
        {
            answers.Add(await Api.Send(client, new("GET", url), id));
        }

        return [.. answers];
    }
}
```

If the search forgets to look at the owner, the test fails with the one request that shows it:

```text
value = [ApiRequest { Method = "GET", Url = "/orders/search?q=", Body = null }]
---- Assert.DoesNotContain() Failure: Sub-string found
```

Data that all users share, such as a public list of products, would fail this test when Bob adds to it. Leave it out of `Views`.

## Test that every endpoint needs a login

The app knows its endpoints, so this test also finds one that you forgot to list above:

```csharp
public class LoginTests(ShopApp app) : IClassFixture<ShopApp>
{
    [Fact]
    public void EveryEndpoint_NeedsALogin_OrSaysThatItDoesNot()
    {
        var open = app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAuthorizeData>() is null)
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null);

        Assert.Empty(open.Select(endpoint => endpoint.DisplayName));
    }
}
```

Mark the endpoints that are open on purpose with `AllowAnonymous()` or `[AllowAnonymous]`. If your app sets a `FallbackPolicy`, endpoints without metadata need a login too, and you don't need this test.

## Test the rules of your app

No general test knows that an order is paid once, or who may become an admin. Write those rules yourself:

```csharp
public class ShopRuleTests(ShopApp app) : IClassFixture<ShopApp>
{
    [Fact]
    public async Task Order_IsPaidOnce()
    {
        await Property.ForAll(Strategy.Integers(2, 5), async times =>
        {
            using var ann = app.ClientOf("ann");
            var id = await AddOrder(ann, "text");

            var answers = await Task.WhenAll(Enumerable.Range(0, times)
                .Select(_ => Task.Run(() => ann.PostAsync($"/orders/{id}/pay", null))));

            Assert.Single(answers, answer => answer.IsSuccessStatusCode);
        });
    }

    [Fact]
    public async Task Ann_CantMakeHerselfAdmin()
    {
        using var ann = app.ClientOf("ann");

        await ann.PutAsJsonAsync("/profile", new { Name = "Ann", IsAdmin = true });

        Assert.False((await ann.GetFromJsonAsync<Profile>("/profile"))!.IsAdmin);
    }

    private static async Task<int> AddOrder(HttpClient client, string text)
    {
        using var response = await client.PostAsJsonAsync("/orders", new NewOrder(text, 1));
        return (await response.Content.ReadFromJsonAsync<Order>())!.Id;
    }
}
```

The first one sends the requests at the same time, because a check such as "is it paid already?" often works for one request after the other, but not for two at once. It can miss a gap, because the timing is different in each run. To test a class for this without a server, see [How to find race conditions](find-race-conditions.md).

## Know the limits

- **Only what is in the list is tested.** A new endpoint needs a new line.
- **It tests your code, not the setup of the server.** It doesn't look at certificates, headers, old packages or secrets in the code.
- **It rarely finds paths to files outside of a folder.** That needs the right number of `../` and a file that exists. Test such code with its own strategy.
- **Slow input needs another test.** See [How to audit a regex](audit-regex-for-redos.md) and [How to test code for slowness](test-for-slowness.md).
- **It doesn't replace a review** or a security test by a person.

## Other tools

- **[Schemathesis](https://schemathesis.readthedocs.io/)** reads the OpenAPI description of an API and tests all of its endpoints without a list. It checks for server errors, answers that don't match the description, and endpoints that ignore the login. With two users, it also checks whether one can read an object of the other.
- **[ZAP](https://www.zaproxy.org/docs/docker/api-scan)** scans a running app from outside for many known attacks, also from an OpenAPI description.

Both work without code of your own, but they don't know the rules of your app. They need a running server, and the tests on this page run with your other tests.

## See also

- [How to test an MCP server for security gaps](test-mcp-server-security.md)
- [How to test authorization policies](test-authorization-policies.md)
- [How to test the order of middleware](test-middleware-order.md)
- [How to test damaged files](test-damaged-files.md), for uploads
