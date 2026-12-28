# Telemetry reference

Conjecture emits OpenTelemetry traces and metrics via the BCL `System.Diagnostics` APIs. Both are always available; they produce zero overhead when no listener is registered.

See [How to configure OpenTelemetry observability](../how-to/configure-otel.md) for wiring instructions.

## ActivitySource

**Name:** `"Conjecture.Core"`
**Version:** assembly informational version

Subscribe with `source.Name == "Conjecture.Core"` in your `ActivityListener.ShouldListenTo` predicate.

### Spans

#### `PropertyTest`

Root span — one per property test run.

| Tag | Type | Description |
|---|---|---|
| `conjecture.seed` | `string` | The seed that the test sets, such as `"0x00000000DEADBEEF"`, or `"random"` |
| `conjecture.max_examples` | `int` | Value of `ConjectureSettings.MaxExamples` |
| `test.name` | `string` | Test method name. Only with `[PropertyTest]` |
| `test.class.name` | `string` | Test class name. Only with `[PropertyTest]` |
| `test.status` | `string` | `"pass"` or `"fail"` — set immediately before the span is stopped |

#### `PropertyTest.Generation`

Child of `PropertyTest`. Wraps the generation loop.

| Tag | Type | Description |
|---|---|---|
| `examples` | `int` | Number of valid examples generated |
| `failures` | `int` | Number of different failures found during generation (`0` to `5`) |
| `rejections` | `int` | Number of examples rejected by `Property.Assume()` or `Property.KnownBug()` |

#### `PropertyTest.Shrinking`

Child of `PropertyTest`. One for each different failure, while shrinking runs.

| Tag | Type | Description |
|---|---|---|
| `reductions` | `int` | Number of successful shrink steps |

#### `PropertyTest.Targeting`

Child of `PropertyTest`. Only emitted when `ConjectureSettings.UseTargeting = true` and at least one label was observed during generation.

| Tag | Type | Description |
|---|---|---|
| `labels` | `string` | Comma-separated list of targeting label names |
| `best_score` | `double` | Highest score achieved across all labels |

---

## Meter

**Name:** `"Conjecture.Core"`
**Version:** assembly informational version

Subscribe with `instrument.Meter.Name == "Conjecture.Core"` in your `MeterListener.InstrumentPublished` callback.

### Metrics

#### `conjecture.property.examples_total`

**Type:** Counter (`long`)
**Unit:** `examples`

Total number of valid examples generated across all property test runs.

#### `conjecture.property.failures_total`

**Type:** Counter (`long`)
**Unit:** `failures`

Total number of failures found. One failure equals one failing property run, regardless of how many examples were generated or how many different failures it found.

#### `conjecture.property.duration_seconds`

**Type:** Histogram (`double`)
**Unit:** `s`

How long each run took to generate and test examples, with shrinking if it failed. The targeting phase isn't part of it.

#### `conjecture.generation.rejections_total`

**Type:** Counter (`long`)
**Unit:** `rejections`

Total number of examples rejected by `Property.Assume()`. High values relative to `examples_total` indicate an over-constrained strategy.

#### `conjecture.shrink.passes_total`

**Type:** Counter (`long`)
**Unit:** `passes`

Number of shrink pass invocations. The tag `pass_name` has the name of the pass, such as `zero_blocks`, `delete_blocks` or `lex_minimize`. Only incremented when shrinking runs.

#### `conjecture.shrink.reductions_total`

**Type:** Counter (`long`)
**Unit:** `reductions`

Total number of successful shrink reductions across all passes.

#### `conjecture.targeting.best_score`

**Type:** Histogram (`double`)

The best score of each label at the end of the targeting phase. It isn't tagged with the label. Only recorded when targeting runs.

#### `conjecture.database.replays_total`

**Type:** Counter (`long`)
**Unit:** `replays`

Number of stored failing examples replayed from the example database at the start of a run.

#### `conjecture.database.saves_total`

**Type:** Counter (`long`)
**Unit:** `saves`

Number of times that a run saved its shrunk counterexamples to the example database.

## Changes between versions

A new version can add, rename or remove spans, tags and metrics. The [changelog](../changelog.md) says so. See [Versions and compatibility](versions.md).
