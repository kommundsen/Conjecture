# How to export counterexamples to files

When a property test fails and is shrunk, Conjecture can write the minimal counterexample to a file. This is useful for saving reproducers as CI artifacts, sharing failures with teammates, or feeding them to other tools.

## Enable export

Set `ExportReproductionOnFailure = true` in settings:

```csharp
[Property(ExportReproductionOnFailure = true)]
public bool My_property(int value) => value < 1000;
```

Or at the assembly level to export all failures:

```csharp
[assembly: ConjectureSettings(ExportReproductionOnFailure = true)]
```

## Configure the output path

By default, repros are written to `.conjecture/repros/`. Override with `ReproductionOutputPath`:

```csharp
[Property(ExportReproductionOnFailure = true, ReproductionOutputPath = "artifacts/repros/")]
public bool My_property(int value) => value < 1000;
```

Or assembly-wide:

```csharp
[assembly: ConjectureSettings(
    ExportReproductionOnFailure = true,
    ReproductionOutputPath = "artifacts/repros/")]
```

## Output format

Each exported file is named after the test class, the method and the time of the failure:

```text
artifacts/repros/
  MyTests_My_property_20260509143000.cs
```

The file contains a test that calls the property with the shrunk values. For the property above:

```csharp
[Property(Seed = 0xDEADBEEF)]
[Fact]
public void Counterexample()
{
    int value = 1000;
    Assert.True(new MyTests().My_property(value));
}
```

Copy the method into a test class and keep one of the two attributes: `[Fact]` to run it with these values.

## CI artifact example

In a GitHub Actions workflow:

```yaml
- name: Run tests
  run: dotnet test

- name: Upload repros
  if: failure()
  uses: actions/upload-artifact@v4
  with:
    name: conjecture-repros
    path: artifacts/repros/
```

## See also

- [Reference: Settings](../reference/settings.md) — `ExportReproductionOnFailure`, `ReproductionOutputPath`
- [How to reproduce a failure](reproduce-a-failure.md) — pin a seed to replay a failure
