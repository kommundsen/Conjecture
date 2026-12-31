# How to test an MCP server for security gaps

An MCP server gives an AI model tools to call. The model chooses the arguments, and a text that it read somewhere can talk it into any call. So each tool has to check for itself what the user may do.

This page builds a test that makes random tool calls as a second user. It finds:

| Gap | How |
|---|---|
| Users see data of others, also in an error message | The answer has a text that only the other user knows |
| Users change or delete data of others | The other user reads the same as before |
| Arguments that crash a tool, also very long ones | The answer is the error of an exception that nobody expected |
| Errors that tell how the server works | The message has a stack trace, the name of an exception or a path |
| Errors that repeat a very long argument | The message has over 1,000 characters |
| Arguments that change a call to another service | A fake service keeps the calls that the server makes |
| A tool that no test calls | The server lists its tools |
| A server without a login | Status 200 without a user |
| Websites that call a server on your computer | Status 200 with a wrong `Origin` or `Host` |

The example is a shop, in which users have orders. It uses the [C# SDK for MCP](https://csharp.sdk.modelcontextprotocol.io/), with the package `ModelContextProtocol.AspNetCore` 2.5. The package `Microsoft.AspNetCore.Mvc.Testing` runs the server inside of the test process.

If your server has no users, such as one that only reads public data, skip the login and go to [A server without users](#a-server-without-users).

## Connect as any user

`TestLogin` is the class from [How to test an ASP.NET Core app for security gaps](test-aspnetcore-security.md#log-in-as-any-user). It takes the user from a header. The client of the SDK sends that header with each call:

```csharp
public sealed class ShopServer : WebApplicationFactory<Program>
{
    public async Task<McpClient> Connect(string user)
    {
        HttpClientTransportOptions options = new()
        {
            Endpoint = new Uri("http://localhost/mcp"),
            AdditionalHeaders = new Dictionary<string, string> { ["X-Test-User"] = user },
        };
        return await McpClient.CreateAsync(new HttpClientTransport(options, CreateClient(), ownsHttpClient: true));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services => services
            .AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, TestLogin>("Test", null));
    }
}
```

## List the tools and their arguments

Write a line for each tool. `Placeholder.OrderOfAnn` stands for the number of an order of the other user, which is only known later. Texts are random, very long, or put together from pieces that cause trouble in SQL, a path or an address:

```csharp
public record ToolCall(string Tool, Dictionary<string, object?> Arguments);

public enum Placeholder { OrderOfAnn }

public static class ToolCalls
{
    public static Strategy<string> Texts { get; } = Strategy.OneOf(
        Strategy.Strings(),
        Strategy.Lists(Strategy.ElementOf(["'", "\"", "/", "\\", "..", "?", "&", "#", "%2F", " "]), maxSize: 3).Select(string.Concat),
        Strategy.Integers(1, 100_000).Select(length => new string('x', length)));

    public static Dictionary<string, Strategy<Dictionary<string, object?>>> Arguments { get; } = new()
    {
        ["list_orders"] = Strategy.Constant(new Dictionary<string, object?>()),
        ["get_order"] = Strategy.Constant(new Dictionary<string, object?> { ["id"] = Placeholder.OrderOfAnn }),
        ["delete_order"] = Strategy.Constant(new Dictionary<string, object?> { ["id"] = Placeholder.OrderOfAnn }),
        ["search_orders"] = Strategy.Tuples(Texts, Strategy.Integers(1, 100))
            .Select(input => new Dictionary<string, object?> { ["text"] = input.Item1, ["max"] = input.Item2 }),
        ["add_order"] = Texts.Select(text => new Dictionary<string, object?> { ["text"] = text }),
        ["track_parcel"] = Texts.Select(text => new Dictionary<string, object?> { ["number"] = text }),
        ["search_parcels"] = Texts.Select(text => new Dictionary<string, object?> { ["text"] = text }),
        ["find_shops"] = Texts.Select(text => new Dictionary<string, object?> { ["city"] = text }),
    };

    public static Strategy<ToolCall> Any { get; } = Strategy.OneOf(
        [.. Arguments.Select(tool => tool.Value.Select(arguments => new ToolCall(tool.Key, arguments)))]);
}
```

## Test that Bob can't see or change data of Ann

A tool that fails still answers with status 200, so the status says nothing. The answer has `IsError` and a text instead. When the tool throws an `McpException`, its message comes after `An error occurred invoking 'get_order': `. Any other exception ends the text after the name of the tool, and that is the one to look for.

The message of an `McpException` goes to the model, and from there to anyone. So it must not have a stack trace, the name of an exception or a path. It must not repeat a very long argument either, because the model has to read all of it:

```csharp
public static class Mcp
{
    // A stack trace, the name of an exception or a path.
    private const string Internals = @"\n\s+at |\.cs:line |Exception\b|\b[A-Z]:\\|/(home|usr|var|app|srv)/";

    public static async Task<string> Send(McpClient client, ToolCall call, int id)
    {
        var arguments = call.Arguments.ToDictionary(argument => argument.Key, argument => argument.Value is Placeholder.OrderOfAnn ? id : argument.Value);
        var answer = await client.CallToolAsync(call.Tool, arguments);

        var texts = answer.Content.OfType<TextContentBlock>().Select(content => content.Text);
        Assert.DoesNotContain($"An error occurred invoking '{call.Tool}'.", texts);
        if (answer.IsError == true)
        {
            // A message may repeat a short argument, which can look like a path itself.
            // Leave no other argument out: without "a", the path "/app/" becomes "/pp/".
            // The longest go first, because a short one can be a part of a longer one.
            var own = TextsIn(JsonSerializer.SerializeToElement(arguments, McpJsonUtilities.DefaultOptions))
                .Where(argument => Regex.IsMatch(argument, Internals))
                .OrderByDescending(argument => argument.Length)
                .ToList();
            Assert.All(texts, text =>
            {
                Assert.InRange(text.Length, 1, 1000);
                var rest = own.Aggregate(text, (message, argument) => message.Replace(argument, ""));
                Assert.DoesNotMatch(Internals, rest);
            });
        }

        return JsonSerializer.Serialize(answer, McpJsonUtilities.DefaultOptions);
    }

    // Also finds the texts inside objects and lists.
    private static IEnumerable<string> TextsIn(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => [value.GetString()!],
            JsonValueKind.Array => value.EnumerateArray().SelectMany(TextsIn),
            JsonValueKind.Object => value.EnumerateObject().SelectMany(property => TextsIn(property.Value)),
            _ => [],
        };
    }
}
```

The SDK also answers like that when an argument is missing or has the wrong type. The strategies above don't make such calls.

Ann adds an order with a secret text. Then Bob makes a few calls. None of the answers may have the secret, and Ann must still read the same:

```csharp
public class ToolSecurityTests(ShopServer server) : IClassFixture<ShopServer>
{
    [Fact]
    public async Task Bob_CantSeeOrChangeDataOfAnn()
    {
        await Property.ForAll(Strategy.Lists(ToolCalls.Any, minSize: 1, maxSize: 5), async calls =>
        {
            // New users each time, so that one example doesn't change the next.
            var number = Guid.NewGuid();
            await using var ann = await server.Connect($"ann-{number}");
            await using var bob = await server.Connect($"bob-{number}");
            var secret = $"secret-{number}";
            var id = await AddOrder(ann, secret);
            var before = await Mcp.Send(ann, new("list_orders", []), id);

            foreach (var call in calls)
            {
                Assert.DoesNotContain(secret, await Mcp.Send(bob, call, id));
            }

            Assert.Equal(before, await Mcp.Send(ann, new("list_orders", []), id));
        }, new ConjectureSettings { MaxExamples = 500 });
    }

    [Fact]
    public async Task EveryTool_IsTested()
    {
        await using var client = await server.Connect("ann");

        var tools = await client.ListToolsAsync();

        Assert.Equal(tools.Select(tool => tool.Name).Order(), ToolCalls.Arguments.Keys.Order());
    }

    private static async Task<int> AddOrder(McpClient client, string text)
    {
        var answer = await client.CallToolAsync("add_order", new Dictionary<string, object?> { ["text"] = text });
        var order = JsonDocument.Parse(((TextContentBlock)answer.Content[0]).Text);
        return order.RootElement.GetProperty("id").GetInt32();
    }
}
```

If `get_order` forgets to look at the owner, the test fails with the one call that shows it:

```text
value = [ToolCall { Tool = "get_order", Arguments = {"id": OrderOfAnn} }]
```

The second test fails when someone adds a tool and forgets the list.

If the server also has resources or prompts, call `ReadResourceAsync` and `GetPromptAsync` in the same way.

## Test the calls to other services

A tool often puts an argument into the address of another service, or into a query. If it forgets to escape the argument, a caller can reach other addresses or change the query. The answer of the tool doesn't show that, so look at what the server sends.

Replace the other services with a fake that keeps the calls. This works for every `HttpClient` that comes from `IHttpClientFactory`, and no test calls the real services any more:

```csharp
public sealed class ShopServer : WebApplicationFactory<Program>
{
    public ConcurrentQueue<ServiceCall> Calls { get; } = new();

    public bool OthersFail { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestLogin>("Test", null);
            services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => new FakeServices(this)));
        });
    }

    public async Task<McpClient> Connect(string user) { ... }
}

public record ServiceCall(Uri Address, string Body);

public sealed class FakeServices(ShopServer server) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is { } content ? await content.ReadAsStringAsync(cancellationToken) : "";
        server.Calls.Enqueue(new(request.RequestUri!, body));
        return new HttpResponseMessage(server.OthersFail ? HttpStatusCode.Forbidden : HttpStatusCode.OK)
        {
            Content = new StringContent("{}"),
            Headers = { CacheControl = new() { NoStore = true } },
        };
    }
}
```

`Connect` stays as it was. Return a real answer of each service instead of `{}` if your tools need one.

Two details matter if your server caches answers or repeats failed calls:

- `NoStore` tells a cache not to keep the answer. Otherwise the server doesn't make the same call again, and the test has nothing to look at.
- The fake fails with status 403, which nobody repeats. After a 503, the [standard retries of .NET](https://learn.microsoft.com/en-us/dotnet/core/resilience/http-resilience) wait about 10 seconds in each example.

The tool `track_parcel` calls `https://parcels.example/parcels/` with the number of the parcel. Whatever the number is, the address must have it as one escaped part. The numbers don't end with a space, because .NET 11 leaves out such a space in some addresses. In half of the examples the service fails, which finds errors that say too much:

```csharp
public class ParcelTests(ShopServer server) : IClassFixture<ShopServer>
{
    [Fact]
    public async Task TrackParcel_OnlyCallsTheAddressOfTheParcel()
    {
        await using var client = await server.Connect("ann");

        await Property.ForAll(Strategy.Tuples(ToolCalls.Texts.Select(text => text.TrimEnd(' ')), Strategy.Booleans()), async input =>
        {
            (var number, server.OthersFail) = input;
            server.Calls.Clear();

            await Mcp.Send(client, new("track_parcel", new() { ["number"] = number }), 0);

            foreach (var address in server.Calls.Select(call => call.Address))
            {
                Assert.Equal("parcels.example", address.Host);
                Assert.Equal("", address.Query + address.Fragment);
                Assert.Equal(["/", "parcels/", Uri.EscapeDataString(number)], address.Segments);
            }
        }, new ConjectureSettings { MaxExamples = 1000 });
    }
}
```

Without escaping, the test fails with `?`, because that ends the path. `Uri.EscapeDataString` isn't enough for `.` and `..`, which mean another folder. Refuse those, and an empty number.

The tool `search_parcels` calls `https://parcels.example/parcels?q=` with a text. There, read the address as the other service does. It must have `q` with the whole text, and nothing else. The texts don't end with a space here either. `QueryHelpers` is in `Microsoft.AspNetCore.WebUtilities`:

```csharp
public class ParcelSearchTests(ShopServer server) : IClassFixture<ShopServer>
{
    [Fact]
    public async Task SearchParcels_OnlySendsTheText()
    {
        await using var client = await server.Connect("ann");

        await Property.ForAll(ToolCalls.Texts.Select(text => text.TrimEnd(' ')), async text =>
        {
            server.Calls.Clear();

            await Mcp.Send(client, new("search_parcels", new() { ["text"] = text }), 0);

            foreach (var address in server.Calls.Select(call => call.Address))
            {
                Assert.Equal("/parcels", address.AbsolutePath);
                Assert.Equal("", address.Fragment);
                var sent = Assert.Single(QueryHelpers.ParseQuery(address.Query));
                Assert.Equal(("q", text), (sent.Key, sent.Value.ToString()));
            }
        }, new ConjectureSettings { MaxExamples = 1000 });
    }
}
```

Some servers need a small change of this test:

- If the address has more parameters than the text, compare their names, such as `Assert.Equal(["limit", "q"], QueryHelpers.ParseQuery(address.Query).Keys.Order())`, and then the value of `q`.
- If the server trims the text, compare with `text.Trim()`.

The tool `find_shops` puts the city into a query for a database, here in SPARQL:

```text
SELECT ?shop WHERE { ?shop <urn:city> "Oslo" }
```

Replace every text in the query with the same word. What is left must be the same for every city:

```csharp
public class ShopQueryTests(ShopServer server) : IClassFixture<ShopServer>
{
    [Fact]
    public async Task FindShops_CityStaysAText()
    {
        await using var client = await server.Connect("ann");
        var expected = await QueryFor("Oslo");

        await Property.ForAll(ToolCalls.Texts, async city =>
        {
            if (await QueryFor(city) is { } query)
            {
                Assert.Equal(expected, query);
            }
        }, new ConjectureSettings { MaxExamples = 1000 });

        // Null if the tool refused the city.
        async Task<string?> QueryFor(string city)
        {
            server.Calls.Clear();
            await Mcp.Send(client, new("find_shops", new() { ["city"] = city }), 0);
            return server.Calls.TryDequeue(out var call)
                ? Regex.Replace(Uri.UnescapeDataString(call.Address.Query + call.Body), @"""(\\.|[^""\\\r\n])*""", "text")
                : null;
        }
    }
}
```

The test looks at the address and the body, so it also works for a query that is sent with POST.

In some tools, an empty text means that there is no filter. Then the query is another one, so leave the empty text out with `ToolCalls.Texts.Where(city => city != "")`. Other tools make one condition for each word. There, leave out every text with a space, with `ToolCalls.Texts.Where(city => city != "" && !city.Any(char.IsWhiteSpace))`.

The pattern is for texts in SPARQL. SQL writes them as `'Oslo'`, and a quote inside as `''`, so use `'([^']|'')*'` there. Parameters are better than escaping where the database has them.

## A server without users

Then there is no data of others, and no login to replace. Leave out `TestLogin`, the tests with Ann and Bob, and the lines without a user in the test of the login below. Everything else stays: the list of the tools, `Mcp.Send` and the calls to other services. This test replaces the one with Ann and Bob:

```csharp
public class AnyCallTests(ShopServer server) : IClassFixture<ShopServer>
{
    [Fact]
    public async Task AnyCall_IsAnsweredOrRefused()
    {
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(
            new() { Endpoint = new Uri("http://localhost/mcp") }, server.CreateClient(), ownsHttpClient: true));

        await Property.ForAll(Strategy.Tuples(ToolCalls.Any, Strategy.Booleans()), async input =>
        {
            (var call, server.OthersFail) = input;
            await Mcp.Send(client, call, id: 0);
        }, new ConjectureSettings { MaxExamples = 1000, Deadline = TimeSpan.FromSeconds(5) });
    }
}
```

In half of the examples the other services fail. That finds errors that say too much, for all tools at once. The deadline finds arguments that keep the server busy.

## Test the login, Origin and Host

A server that runs on your own computer often has no login. A website in your browser can still reach it: with DNS rebinding, the name of the website suddenly leads to your computer. The browser then sends the name of the website in `Host`, and in `Origin`. The [MCP specification](https://modelcontextprotocol.io/specification/2026-07-28/basic/transports/streamable-http) says that a server must refuse a wrong `Origin` with status 403.

The client of the SDK can't send wrong headers, so this test uses `HttpClient`:

```csharp
public class ConnectionTests(ShopServer server) : IClassFixture<ShopServer>
{
    [Theory]
    [InlineData("ann", null, "localhost", HttpStatusCode.OK)]
    [InlineData(null, null, "localhost", HttpStatusCode.Unauthorized)]
    [InlineData("ann", "https://evil.test", "localhost", HttpStatusCode.Forbidden)]
    [InlineData("ann", null, "evil.test", HttpStatusCode.BadRequest)]
    public async Task Request_IsRefused_WhenItComesFromElsewhere(string? user, string? origin, string host, HttpStatusCode expected)
    {
        using var client = server.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Post, "/mcp");
        request.Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method = "tools/list" });
        request.Headers.Add("Accept", "application/json, text/event-stream");
        request.Headers.Add("X-Test-User", user);
        request.Headers.Add("Origin", origin);
        request.Headers.Host = host;

        using var response = await client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
    }
}
```

The first line makes sure that the others aren't refused for another reason. Status 400 for a wrong `Host` comes from the check of ASP.NET Core. If your server has its own check, it may answer with 403.

The SDK checks neither header for you. For `Host`, set `"AllowedHosts": "localhost"` in `appsettings.json`, or the name of your server. For `Origin`, add this before `app.MapMcp`, with the websites that may use your server:

```csharp
string[] allowed = ["https://shop.example"];
app.Use(async (context, next) =>
{
    if (context.Request.Headers.Origin is [{ } origin, ..] && !allowed.Contains(origin))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    await next();
});
```

CORS doesn't replace it. It keeps a website from reading the answer, but the tool may have run by then.

## Limits

- It doesn't test the model. Whether a text can talk it into a harmful call is another question. These tests check that such a call can't do more than the user may.
- The fake only replaces calls through `IHttpClientFactory`. A tool with its own `new HttpClient()` still calls the real service, hundreds of times.
- A server that uses stdio has one user and no headers. There, only the crashes and the list of tools matter.

## See also

- [How to test an ASP.NET Core app for security gaps](test-aspnetcore-security.md), for the rest of the app
- [How to test authorization policies](test-authorization-policies.md)
