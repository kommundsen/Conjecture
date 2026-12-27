# Playground prototype

Edit a property in the browser, run it, and watch it shrink. A prototype of the playground idea in [#787](https://github.com/kommundsen/Conjecture/issues/787). It isn't part of the documentation site yet, and CI doesn't build it.

## Try it

```bash
dotnet workload install wasm-tools
docs/playground/build.sh
npx serve docs/playground/bin/site
```

Open the address that `serve` prints, or add `/threads/` for the version with threads.

## How it works

- `PlaygroundCompiler` compiles the code with Roslyn and Conjecture's source generators. It reads the metadata of the assemblies that .NET has already loaded, so there are no reference assemblies to download.
- `PropertyRunner` runs the methods with `[PropertyTest]` through the same internals as the packages for test frameworks. The attribute here is a small copy with only `MaxExamples` and `Seed`.
- `worker.js` runs .NET in a web worker. A slow property doesn't freeze the page, and "Stop" ends the worker and starts another.
- `PlaygroundLibrary` in the project file lists the assemblies that code in the editor can use. Each one adds to the download.

## Measurements

Chromium on a Linux container, with a local server that compresses with gzip and sends no special headers.

| | |
|---|---|
| Download, compressed with gzip | 7.1 MB in 63 files |
| Download, not compressed | 19.6 MB |
| The same without the C# compiler, trimmed to one fixed property | 1.3 MB |
| Until the first run, local server | 1.5 s |
| Until the first run, 20 Mbit/s | 4 s |
| Compile an example | 0.2 to 0.4 s |

## Threads

`threads/` is a second build with `WasmEnableThreads`. Browsers only allow it on a page with the COOP and COEP headers, which GitHub Pages can't send. `service-worker.js` adds them, so the first visit reloads the page once. It only covers the `threads/` folder.

It found the lost update in the example in 40 of 40 runs, and passed the corrected code in 10 of 10.

Threads are experimental in .NET 10, with open bugs such as [dotnet/runtime#129900](https://github.com/dotnet/runtime/issues/129900). .NET has to start on the page's own thread here, so "Stop" reloads the page.

## Not checked yet

- Firefox, Safari and phones.
- The real GitHub Pages. The local server copies its lack of headers, but whether it compresses `.wasm` files decides between 7 and 20 MB.
