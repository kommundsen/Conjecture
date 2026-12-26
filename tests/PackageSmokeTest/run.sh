#!/usr/bin/env bash
# Usage: run.sh <folder with packages> <target framework> <SDK version>
set -euo pipefail

packages=$(realpath "$1")
version=$(basename "$packages"/Conjecture.Core.*.nupkg .nupkg)
work=$(mktemp -d)
cp "$(dirname "$0")"/{PackageSmokeTest.csproj,Program.cs} "$work"
cd "$work"

# Takes a newer patch of the same feature band, but no newer band.
echo "{ \"sdk\": { \"version\": \"$3\", \"rollForward\": \"latestPatch\" } }" > global.json
echo "SDK $(dotnet --version)"

# MSBuild reads these as properties.
export TargetFramework=$2
export ConjectureVersion=${version#Conjecture.Core.}
export RestoreAdditionalProjectSources=$packages
export RestorePackagesPath=$work.packages
dotnet run
