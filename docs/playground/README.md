# Playground

Edit a property in the browser, run it, and watch it shrink. `docs.yml` builds it into the documentation site, under `playground/`.

## Build and test

```bash
dotnet workload install wasm-tools
docs/playground/build.sh
npx serve docs/site/playground
```

The build goes to `docs/site/playground`, where DocFX picks it up. Without it, DocFX warns about links to the playground.

CI runs the browser tests in `test/`, which need Chrome:

```bash
cd docs/playground/test
npm ci
npm test
```

## How it works

- `PlaygroundCompiler` compiles the code with Roslyn and Conjecture's source generators. It reads the metadata of the assemblies that .NET has already loaded, so there are no reference assemblies to download.
- `PropertyRunner` runs the methods with `[PropertyTest]` through the same internals as the packages for test frameworks. The attribute here is a small copy with only `MaxExamples`, `Seed` and `ExplainFailures`. It also runs methods with `[Fact]`, once each, for `Property.ForAll` and `Property.ForAllParallel`.
- `worker.js` runs .NET in a web worker. A slow property doesn't freeze the page, and "Stop" ends the worker and starts another.
- `examples.js` has the samples. Each says what it claims (`about`), why a handwritten test can miss the bug (`missed`) and what to try after a failure (`next`). The page shows the last two until the code is changed, and the browser tests follow the suggestions.
- `PlaygroundLibrary` in the project file lists the assemblies that code in the editor can use. Each one adds to the download.

## Measurements

Chromium on a Linux container, with a local server that compresses with gzip and sends no special headers.

| | |
|---|---|
| Download, compressed with gzip | 7.1 MB in 63 files |
| Download, not compressed (GitHub Pages does compress it) | 19.6 MB |
| The same without the C# compiler, trimmed to one fixed property | 1.3 MB |
| Until the first run, local server | 1.5 s |
| Until the first run, 20 Mbit/s | 4 s |
| Compile an example | 0.2 to 0.4 s |

## Threads

`threads/` is a second build with `WasmEnableThreads`. Browsers only allow it on a page with the COOP and COEP headers, which GitHub Pages can't send. `service-worker.js` adds them, so the first visit reloads the page once. It only covers the `threads/` folder.

Threads are experimental in .NET 10, with open bugs such as [dotnet/runtime#129900](https://github.com/dotnet/runtime/issues/129900). .NET has to start on the page's own thread here, so "Stop" reloads the page.

## Not checked yet

- Firefox, Safari and phones.
