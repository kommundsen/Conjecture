# How to configure OpenTelemetry observability

Conjecture has traces and metrics. They cost nothing until something listens. The [telemetry reference](../reference/telemetry.md) lists them.

## Send them to a collector

```bash
dotnet add package OpenTelemetry
dotnet add package OpenTelemetry.Exporter.OpenTelemetryProtocol
```

Start OpenTelemetry before the first test. Dispose it after the last one, which also sends what is left:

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

Create both providers in the `[OneTimeSetUp]` method of a `[SetUpFixture]` class without a namespace, and dispose them in `[OneTimeTearDown]`:

```csharp
tracing = Sdk.CreateTracerProviderBuilder().AddSource("Conjecture.Core").AddOtlpExporter().Build();
metrics = Sdk.CreateMeterProviderBuilder().AddMeter("Conjecture.Core").AddOtlpExporter().Build();
```

# [MSTest](#tab/mstest)

Create both providers in the `[AssemblyInitialize]` method, and dispose them in `[AssemblyCleanup]`:

```csharp
tracing = Sdk.CreateTracerProviderBuilder().AddSource("Conjecture.Core").AddOtlpExporter().Build();
metrics = Sdk.CreateMeterProviderBuilder().AddMeter("Conjecture.Core").AddOtlpExporter().Build();
```

***

The exporter sends to `http://localhost:4317` by default. To look at the result on your own machine, run the Aspire dashboard:

```bash
docker run --rm -p 18888:18888 -p 4317:18889 mcr.microsoft.com/dotnet/aspire-dashboard:latest
```

## In CI

Set the address of the collector:

```bash
OTEL_EXPORTER_OTLP_ENDPOINT=http://otel-collector:4317 dotnet test
```

In GitHub Actions:

```yaml
- name: Run property tests
  env:
    OTEL_EXPORTER_OTLP_ENDPOINT: ${{ vars.OTEL_COLLECTOR_ENDPOINT }}
  run: dotnet test
```

## Without OpenTelemetry

.NET can listen without a package. Traces:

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

Metrics:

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

Dispose both listeners after the last test. They hear every property in the process, also those of other test classes that run at the same time.

## Names of tests

The span `PropertyTest` has the name of the method and the class in `test.name` and `test.class.name`. `Property.ForAll` doesn't set these.
