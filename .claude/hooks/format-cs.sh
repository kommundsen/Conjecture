#!/bin/bash
# Fixes the whitespace of a .cs file after Edit and Write. Always exits 0, so it never blocks.
# It doesn't load the solution, which takes longer than the timeout. The build finds the other style errors.
# Reads the path without jq, which Git Bash on Windows doesn't have.

FILE=$(sed -n 's/.*"file_path" *: *"\([^"]*\)".*/\1/p' | head -n 1 | sed 's/\\\\/\//g')

case "$FILE" in
  *.cs)
    dotnet format whitespace "$(dirname "$FILE")" --folder --include "$(basename "$FILE")" > /dev/null 2>&1
    ;;
esac

exit 0
