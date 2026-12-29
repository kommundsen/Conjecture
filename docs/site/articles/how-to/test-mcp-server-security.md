# How to test an MCP server for security gaps

An MCP server gives an AI model tools to call. The model chooses the arguments, and a text that it read somewhere can talk it into any call. So each tool has to check for itself what the user may do.

This page builds a test that makes random tool calls as a second user. It finds:

| Gap | How |
|---|---|
| Users see data of others, also in an error message | The answer has a text that only the other user knows |
| Users change or delete data of others | The other user reads the same as before |
| Arguments that crash a tool | The answer is the error of an exception that nobody expected |
| A tool that no test calls | The server lists its tools |
| A server without a login | Status 200 without a user |
| Websites that call a server on your computer | Status 200 with a wrong `Origin` or `Host` |

The example is a shop, in which users have orders. It uses the [C# SDK for MCP](https://csharp.sdk.modelcontextprotocol.io/), with the package `ModelContextProtocol.AspNetCore` 2.5. The package `Microsoft.AspNetCore.Mvc.Testing` runs the server inside of the test process.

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

Write a line for each tool. The argument `id` gets the number of an order of the other user later. Texts are random, or put together from pieces that cause trouble in SQL or a path:

```csharp
public record ToolCall(string Tool, Dictionary<string, object?> Arguments);

public static class ToolCalls
{
    private static readonly Strategy<string> Texts = Strategy.OneOf(
        Strategy.Strings(),
        Strategy.Lists(Strategy.ElementOf(["'", "\"", "/", "\\", "../", " "]), maxSize: 3).Select(string.Concat));

    public static Dictionary<string, Strategy<Dictionary<string, object?>>> Arguments { get; } = new()
    {
        ["list_orders"] = Strategy.Constant(new Dictionary<string, object?>()),
        ["get_order"] = Strategy.Constant(new Dictionary<string, object?> { ["id"] = "of Ann" }),
        ["delete_order"] = Strategy.Constant(new Dictionary<string, object?> { ["id"] = "of Ann" }),
        ["search_orders"] = Texts.Select(text => new Dictionary<string, object?> { ["text"] = text }),
        ["add_order"] = Texts.Select(text => new Dictionary<string, object?> { ["text"] = text }),
    };

    public static Strategy<ToolCall> Any { get; } = Strategy.OneOf(
        [.. Arguments.Select(tool => tool.Value.Select(arguments => new ToolCall(tool.Key, arguments)))]);
}
```

## Test that Bob can't see or change data of Ann

A tool that fails still answers with status 200, so the status says nothing. The answer has `IsError` and a text instead. When the tool throws an `McpException`, its message comes after `An error occurred invoking 'get_order': `. Any other exception ends the text after the name of the tool, and that is the one to look for:

```csharp
public static class Mcp
{
    public static async Task<string> Send(McpClient client, ToolCall call, int id)
    {
        var arguments = call.Arguments.ToDictionary(argument => argument.Key, argument => argument.Key == "id" ? id : argument.Value);
        var answer = await client.CallToolAsync(call.Tool, arguments);

        var texts = answer.Content.OfType<TextContentBlock>().Select(content => content.Text);
        Assert.DoesNotContain($"An error occurred invoking '{call.Tool}'.", texts);
        return JsonSerializer.Serialize(answer, McpJsonUtilities.DefaultOptions);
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
value = [ToolCall { Tool = "get_order", Arguments = {"id": "of Ann"} }]
```

The second test fails when someone adds a tool and forgets the list.

If the server also has resources or prompts, call `ReadResourceAsync` and `GetPromptAsync` in the same way.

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

The first line makes sure that the others aren't refused for another reason.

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

## Know the limits

- **It doesn't test the model.** Whether a text can talk it into a harmful call is another question. These tests check that such a call can't do more than the user may.
- **Tools that call other services** need fakes for those, or the test calls the real ones hundreds of times.
- **A server that uses stdio** has one user and no headers. There, only the crashes and the list of tools matter.

## See also

- [How to test an ASP.NET Core app for security gaps](test-aspnetcore-security.md), for the rest of the app
- [How to test authorization policies](test-authorization-policies.md)
