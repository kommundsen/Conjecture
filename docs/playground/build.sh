#!/usr/bin/env bash
# Builds the playground, without and with threads, into docs/site/playground. DocFX copies it into the site.
# Needs the workload: dotnet workload install wasm-tools
set -euo pipefail
cd "$(dirname "$0")"
out="$(realpath ../site)/playground"
rm -rf "$out" bin/publish obj
# The packages carry their debug symbols inside the assemblies. Nobody debugs the playground, so its download stays without them.
# Both builds use the same obj folder, so the second one starts clean.
dotnet publish -c Release -p:DebugType=portable -o bin/publish/single
rm -rf obj
dotnet publish -c Release -p:DebugType=portable -o bin/publish/threads -p:WasmEnableThreads=true
cp -r bin/publish/single/wwwroot "$out"
cp -r bin/publish/threads/wwwroot/_framework "$out/threads/_framework"
# GitHub Pages compresses by itself, and never serves these.
find "$out" \( -name '*.br' -o -name '*.gz' \) -delete
