# How to configure OpenTelemetry observability

Conjecture emits trace spans and metrics via `System.Diagnostics.ActivitySource` and `System.Diagnostics.Metrics.Meter`. No OTel SDK is required to receive them — any compatible listener or collector works.

> [!NOTE]
> Telemetry is inert until a listener is registered. There is zero overhead when no listener is attached.

## Using the BCL listener API (zero dependencies)

Register listeners directly in your test project — no NuGet packages required.

### Traces

```csharp
using System.Diagnostics;

ActivityListener listener = new()
{
    ShouldListenTo = source => source.Name == "Conjecture.Core",
    Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
    ActivityStarted = activity => Console.WriteLine($"[START] {activity.OperationName}"),
    ActivityStopped = activity =>
        Console.WriteLine($"[STOP]  {activity.OperationName} status={activity.GetTagItem("test.status")}"),
};
ActivitySource.AddActivityListener(listener);
```

### Metrics

```csharp
using System.Diagnostics.Metrics;

MeterListener meterListener = new();
meterListener.InstrumentPublished = (instrument, listener) =>
{
    if (instrument.Meter.Name == "Conjecture.Core")
    {
        listener.EnableMeasurementEvents(instrument);
    }
};
meterListener.SetMeasurementEventCallback<long>((instrument, value, _, _) =>
    Console.WriteLine($"{instrument.Name}: {value}"));
meterListener.SetMeasurementEventCallback<double>((instrument, value, _, _) =>
    Console.WriteLine($"{instrument.Name}: {value:F3}"));
meterListener.Start();
```

Dispose both listeners after the last test. They hear every property that runs in the process, also those of other test classes that run at the same time.

## Using the OpenTelemetry SDK

Install the SDK and an exporter in your test project:

```bash
dotnet add package OpenTelemetry
dotnet add package OpenTelemetry.Exporter.OpenTelemetryProtocol
```

Start it before the first test, and dispose it after the last one, which also sends what is left:

# [xUnit v3](#tab/xunit-v3)

```csharp
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

[assembly: AssemblyFixture(typeof(Telemetry))]

public sealed class Telemetry : IDisposable
{
    private readonly TracerProvider tracing = Sdk.CreateTracerProviderBuilder()
        .AddSource("Conjecture.Core")
        .AddOtlpExporter()
        .Build();

    private readonly MeterProvider metrics = Sdk.CreateMeterProviderBuilder()
        .AddMeter("Conjecture.Core")
        .AddOtlpExporter()
        .Build();

    public void Dispose()
    {
        tracing.Dispose();
        metrics.Dispose();
    }
}
```

# [NUnit](#tab/nunit)

Build the two providers in the `[OneTimeSetUp]` method of a `[SetUpFixture]` class without a namespace, and dispose them in `[OneTimeTearDown]`:

```csharp
tracing = Sdk.CreateTracerProviderBuilder().AddSource("Conjecture.Core").AddOtlpExporter().Build();
metrics = Sdk.CreateMeterProviderBuilder().AddMeter("Conjecture.Core").AddOtlpExporter().Build();
```

# [MSTest](#tab/mstest)

Build the two providers in the `[AssemblyInitialize]` method, and dispose them in `[AssemblyCleanup]`:

```csharp
tracing = Sdk.CreateTracerProviderBuilder().AddSource("Conjecture.Core").AddOtlpExporter().Build();
metrics = Sdk.CreateMeterProviderBuilder().AddMeter("Conjecture.Core").AddOtlpExporter().Build();
```

***

The exporter sends to `http://localhost:4317` by default. The Aspire dashboard is one way to look at the result on your own machine. It runs without an Aspire project:

```bash
docker run --rm -p 18888:18888 -p 4317:18889 mcr.microsoft.com/dotnet/aspire-dashboard:latest
```

## Exporting to an OTLP collector in CI

Set the standard OTel environment variables before running tests:

```bash
OTEL_EXPORTER_OTLP_ENDPOINT=http://otel-collector:4317 dotnet test
```

GitHub Actions example:

```yaml
- name: Run property tests
  env:
    OTEL_EXPORTER_OTLP_ENDPOINT: ${{ vars.OTEL_COLLECTOR_ENDPOINT }}
  run: dotnet test
```

## Test names in traces

Every `[PropertyTest]` test puts its method and class name on the root `PropertyTest` span, in the tags `test.name` and `test.class.name`. Runs started with `Property.ForAll` don't have these tags.

See the [telemetry reference](../reference/telemetry.md) for the full span and metric catalog.
