# Telemetry reference

The traces and metrics that Conjecture writes for OpenTelemetry. They cost nothing while nobody listens. To turn them on, see [How to configure OpenTelemetry](../how-to/configure-otel.md).

## Traces

The `ActivitySource` has the name `Conjecture.Core` and the version of the package.

### `PropertyTest`

One for each run of a property. The others are inside it.

| Tag | Type | Description |
|---|---|---|
| `conjecture.seed` | `string` | The seed that the test sets, such as `"0x00000000DEADBEEF"`, or `"random"` |
| `conjecture.max_examples` | `int` | Value of `ConjectureSettings.MaxExamples` |
| `test.name` | `string` | Test method name. Only with `[PropertyTest]` |
| `test.class.name` | `string` | Test class name. Only with `[PropertyTest]` |
| `test.status` | `string` | `"pass"` or `"fail"` |

### `PropertyTest.Generation`

Generating the examples and running the test on them.

| Tag | Type | Description |
|---|---|---|
| `examples` | `int` | Number of valid examples generated |
| `failures` | `int` | Number of different failures found during generation (`0` to `5`) |
| `rejections` | `int` | Number of examples rejected by `Property.Assume()` or `Property.KnownBug()` |

### `PropertyTest.Shrinking`

One for each different failure that is shrunk.

| Tag | Type | Description |
|---|---|---|
| `reductions` | `int` | Number of successful shrink steps |

### `PropertyTest.Targeting`

Targeted testing. Only when `UseTargeting` is on and the test calls `Property.Maximize` or `Property.Minimize`.

| Tag | Type | Description |
|---|---|---|
| `labels` | `string` | Names of the labels, separated by commas |
| `best_score` | `double` | Highest score of all labels |

## Metrics

The `Meter` has the name `Conjecture.Core` and the version of the package.

| Metric | Type | Unit | What it counts or measures |
|---|---|---|---|
| `conjecture.property.examples_total` | Counter (`long`) | `examples` | Valid examples in all runs |
| `conjecture.property.failures_total` | Counter (`long`) | `failures` | Runs that failed. A run counts once, also when it found several failures |
| `conjecture.property.duration_seconds` | Histogram (`double`) | `s` | Time of each run, with shrinking but without targeted testing |
| `conjecture.generation.rejections_total` | Counter (`long`) | `rejections` | Examples rejected by `Property.Assume()`. If it is high compared to `examples_total`, the strategy fits the test badly |
| `conjecture.shrink.passes_total` | Counter (`long`) | `passes` | How many times a [shrink pass](../explanation/shrinking.md#the-shrink-passes) ran. The tag `pass_name` has its name, such as `zero_blocks`, `delete_blocks` or `lex_minimize` |
| `conjecture.shrink.reductions_total` | Counter (`long`) | `reductions` | How many times an example got smaller |
| `conjecture.targeting.best_score` | Histogram (`double`) | | Best score of each label after targeted testing. The label isn't in a tag |
| `conjecture.database.replays_total` | Counter (`long`) | `replays` | Saved examples that were run again at the start of a run |
| `conjecture.database.saves_total` | Counter (`long`) | `saves` | Runs that saved failing examples |

## Changes between versions

A new version can add, rename or remove spans, tags and metrics. The [changelog](../changelog.md) says so. See [Versions and compatibility](versions.md).
