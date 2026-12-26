# How to test the binding of configuration

A wrong setting often shows up long after the application starts. Test that your options bind from every source, and that bad values are found by the validation.

```csharp
public sealed class RetryOptions
{
    [Range(0, 10)]
    public int MaxAttempts { get; set; } = 3;

    [Required]
    public string Endpoint { get; set; } = "";

    public TimeSpan Delay { get; set; }
}
```

## Test that every value binds

```csharp
public class RetryOptionsBindingTests
{
    [PropertyTest]
    public void Options_BindFromStrings(int maxAttempts, string endpoint, TimeSpan delay)
    {
        var options = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Retry:MaxAttempts"] = maxAttempts.ToString(CultureInfo.InvariantCulture),
                ["Retry:Endpoint"] = endpoint,
                ["Retry:Delay"] = delay.ToString("c", CultureInfo.InvariantCulture),
            })
            .Build()
            .GetSection("Retry")
            .Get<RetryOptions>()!;

        Assert.Equal(maxAttempts, options.MaxAttempts);
        Assert.Equal(endpoint, options.Endpoint);
        Assert.Equal(delay, options.Delay);
    }
}
```

This finds a property without a setter, or one that was renamed while the key in the configuration was not.

## Test that JSON and environment variables agree

```csharp
public class RetryOptionsSourceTests
{
    [PropertyTest]
    public void Options_AreTheSameFromJsonAndFromTheEnvironment(int maxAttempts, TimeSpan delay)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new { Retry = new { MaxAttempts = maxAttempts, Delay = delay } });
        var fromJson = Bind(builder => builder.AddJsonStream(new MemoryStream(json)));

        Environment.SetEnvironmentVariable("RETRYTEST_Retry__MaxAttempts", maxAttempts.ToString(CultureInfo.InvariantCulture));
        Environment.SetEnvironmentVariable("RETRYTEST_Retry__Delay", delay.ToString("c", CultureInfo.InvariantCulture));
        var fromEnvironment = Bind(builder => builder.AddEnvironmentVariables("RETRYTEST_"));

        Assert.Equal(fromJson.MaxAttempts, fromEnvironment.MaxAttempts);
        Assert.Equal(fromJson.Delay, fromEnvironment.Delay);
    }

    private static RetryOptions Bind(Action<IConfigurationBuilder> addSource)
    {
        ConfigurationBuilder builder = new();
        addSource(builder);
        return builder.Build().GetSection("Retry").Get<RetryOptions>()!;
    }
}
```

Environment variables belong to the whole process. Use a prefix that no other test uses.

## Test the validation

Say in the test what is valid, and compare it with the validation that runs in the application:

```csharp
public class RetryOptionsValidationTests
{
    [PropertyTest]
    public void Validation_AcceptsOnlyValidOptions([StrategyRange(-2, 12)] int maxAttempts, string endpoint)
    {
        ServiceCollection services = new();
        services.AddOptions<RetryOptions>()
            .Configure(options => (options.MaxAttempts, options.Endpoint) = (maxAttempts, endpoint))
            .ValidateDataAnnotations();
        using var provider = services.BuildServiceProvider();

        var error = Record.Exception(() => provider.GetRequiredService<IOptions<RetryOptions>>().Value);

        var isValid = maxAttempts is >= 0 and <= 10 && !string.IsNullOrWhiteSpace(endpoint);
        Assert.Equal(isValid, error is null);
        Assert.True(error is null or OptionsValidationException);
    }
}
```

`ValidateDataAnnotations` is in the package `Microsoft.Extensions.Options.DataAnnotations`.

The range is a little wider than the valid one, so that values just inside and just outside of it are tested often. Without `[StrategyRange]`, almost no value would be between 0 and 10.
