#!/usr/bin/env bash
# Builds the playground, without and with threads, into one folder of static files.
# Needs the workload: dotnet workload install wasm-tools
set -euo pipefail
cd "$(dirname "$0")"
out="$PWD/bin/site"
rm -rf "$out" bin/publish obj
dotnet publish -c Release -o bin/publish/single
rm -rf obj
dotnet publish -c Release -o bin/publish/threads -p:WasmEnableThreads=true
cp -r bin/publish/single/wwwroot "$out"
cp -r bin/publish/threads/wwwroot/_framework "$out/threads/_framework"
# GitHub Pages compresses by itself, and never serves these.
find "$out" \( -name '*.br' -o -name '*.gz' \) -delete
