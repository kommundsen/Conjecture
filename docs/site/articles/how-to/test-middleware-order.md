# How to test the order of middleware

In ASP.NET Core, the order of middleware decides what protects what. If the middleware checks its own requirements, a wrong order should fail safely instead of opening a door. Generate every order, and test that.

No server is needed: `ApplicationBuilder` builds the pipeline, and `DefaultHttpContext` is the request.

```csharp
public static class ShopPipeline
{
    public static readonly IReadOnlyList<string> Steps = ["errors", "authenticate", "authorize"];

    public static RequestDelegate Build(IEnumerable<string> steps)
    {
        ApplicationBuilder app = new(new ServiceCollection().BuildServiceProvider());
        foreach (var step in steps)
        {
            app.Use(step switch
            {
                "errors" => HandleErrors,
                "authenticate" => Authenticate,
                _ => Authorize,
            });
        }

        app.Run(context => context.Response.WriteAsync("secret"));
        return app.Build();
    }

    private static async Task HandleErrors(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (InvalidOperationException)
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        }
    }

    private static Task Authenticate(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Headers.Authorization == "let me in")
        {
            context.User = new(new ClaimsIdentity("header"));
        }

        return next(context);
    }

    private static Task Authorize(HttpContext context, RequestDelegate next)
    {
        if (context.User.Identity is { IsAuthenticated: true })
        {
            return next(context);
        }

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }
}
```

## Generate an order

Take the steps one by one, and put each at a generated position:

```csharp
public static class Orders
{
    public static Strategy<List<T>> Of<T>(IReadOnlyList<T> items)
    {
        return Strategy.Compose(context =>
        {
            List<T> order = [];
            foreach (var item in items)
            {
                order.Insert(context.Generate(Strategy.Integers(0, order.Count)), item);
            }

            return order;
        });
    }
}
```

## Test that no order lets a stranger in

```csharp
public class MiddlewareOrderTests
{
    [Fact]
    public Task AnyOrder_WithoutCredentials_IsRejected()
    {
        return Property.ForAll(Orders.Of(ShopPipeline.Steps), async steps =>
        {
            DefaultHttpContext context = new();

            await ShopPipeline.Build(steps)(context);

            Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        });
    }

    [Fact]
    public Task AuthenticateBeforeAuthorize_WithCredentials_IsLetIn()
    {
        return Property.ForAll(Orders.Of(ShopPipeline.Steps), async steps =>
        {
            DefaultHttpContext context = new();
            context.Request.Headers.Authorization = "let me in";

            await ShopPipeline.Build(steps)(context);

            var isLetIn = context.Response.StatusCode == StatusCodes.Status200OK;
            Assert.Equal(steps.IndexOf("authenticate") < steps.IndexOf("authorize"), isLetIn);
        });
    }
}
```

The second test also describes the order that your application needs. When it fails, the message shows the order that broke it.

With more than a few steps there are more orders than examples: five steps have 120, and a test runs 100 examples by default. Raise `MaxExamples` to try more.

## Test your own pipeline

To test the order in `Program.cs`, use `WebApplicationFactory`. It starts the whole application, so generate requests instead of orders.
