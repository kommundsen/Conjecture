#!/usr/bin/env bash
# Usage: run.sh <folder with packages> <target framework> <SDK version>
set -euo pipefail

packages=$(realpath "$1")
version=$(basename "$packages"/Conjecture.Core.*.nupkg .nupkg)
work=$(mktemp -d)

# Not a .csproj in the repository, because an editor that opens the folder tries to load it, without the properties below.
cp "$(dirname "$0")/PackageSmokeTest.csproj.template" "$work/PackageSmokeTest.csproj"
cp "$(dirname "$0")/Program.cs" "$work"
cd "$work"

# Takes a newer patch of the same feature band, but no newer band.
echo "{ \"sdk\": { \"version\": \"$3\", \"rollForward\": \"latestPatch\" } }" > global.json
echo "SDK $(dotnet --version)"

# MSBuild reads these as properties.
export TargetFramework=$2
export ConjectureVersion=${version#Conjecture.Core.}
export RestoreAdditionalProjectSources=$packages
export RestorePackagesPath=$work.packages
dotnet run 2>&1 | tee output.txt

if [[ $2 == net11.0 ]] && ! grep -q "warning CON315: .*'Message.Hidden'" output.txt; then
    echo "There was no warning CON315 for the closed record Message"
    exit 1
fi
