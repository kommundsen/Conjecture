#!/usr/bin/env bash
# Usage: check-dependencies.sh <folder with packages>
# Checks which versions the packages for test frameworks accept. The wrong ones would only fail when a user's tests run.
# Also checks that the skills for coding agents are in the folder where tools look for them.
set -euo pipefail

core=$(basename "$1"/Conjecture.Core.*.nupkg .nupkg)
version=${core#Conjecture.Core.}

check() {
    local nuspec
    nuspec=$(unzip -p "$1/Conjecture.$2.$version.nupkg" "Conjecture.$2.nuspec")
    for dependency in "id=\"Conjecture.Core\" version=\"\[$version\]\"" "id=\"$3\" version=\"\[[0-9.]*, [0-9]*\.0\.0)\""; do
        if ! grep -q "$dependency" <<< "$nuspec"; then
            echo "Conjecture.$2 has no dependency $dependency:"
            grep "<dependency " <<< "$nuspec"
            exit 1
        fi
    done

    local files
    files=$(unzip -Z1 "$1/Conjecture.$2.$version.nupkg")
    for skill in conjecture-write-properties conjecture-plant-mistakes; do
        if ! grep -qx "skills/$skill/SKILL.md" <<< "$files"; then
            echo "Conjecture.$2 doesn't contain the skill $skill"
            exit 1
        fi
    done
}

check "$1" Xunit.V3 xunit.v3.extensibility.core
check "$1" NUnit NUnit
check "$1" MSTest MSTest.TestFramework
echo "The packages accept the right versions and contain the skills"
