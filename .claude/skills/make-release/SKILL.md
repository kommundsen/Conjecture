---
name: make-release
description: >
  Prepare and publish a release of Conjecture. Use when the user wants to cut a release,
  or says "prepare a release" or "/make-release <version>".
---

# Make a release

Input: a version such as `v0.47.0`. Without one, suggest it: new public API or a breaking change means a new minor version, only fixes a new patch version.

Stop and report if a step fails. The user merges the pull requests and approves the release on GitHub, because a version on nuget.org can't be replaced. Never approve it for them, also not through the API.

## 1. Prepare a branch

1. Move the entries of each `src/**/PublicAPI.Unshipped.txt` to `PublicAPI.Shipped.txt`, and leave only `#nullable enable`. Lines with `*REMOVED*` delete their line in `Shipped.txt`.
2. Move new analyzer rules from `src/Conjecture.Analyzers/AnalyzerReleases.Unshipped.md` to `AnalyzerReleases.Shipped.md`, under a heading for the version.
3. In `CHANGELOG.md`, put the entries under `## [<version without v>] — <date>`, and leave an empty `## [Unreleased]` above it. Compare them with `git log <last tag>..HEAD`, and add what is missing. Write for users, not about the code.

## 2. Check it

1. Run `dotnet test src/`.
2. Pack with the new version: `dotnet pack src/ -c Release -o /tmp/packages -p:MinVerVersionOverride=<version without v>`. This compares the public API with the last release. Every entry in a `CompatibilitySuppressions.xml` must be in the changelog as a breaking change.
3. Try the packages in new xUnit, NUnit and MSTest projects, set up as in `docs/site/articles/quick-start.md`. Include a passing test, a failing test, and a record without Conjecture attributes. New projects show bugs that the tests here miss.
4. Compare the benchmarks with the last tag, checked out in another folder:

   ```bash
   dotnet run -c Release --project src/Conjecture.Benchmarks -- --filter "*" --iterationTime 100 --warmupCount 2 --iterationCount 6
   ```

   This is noisy. Run the benchmarks that look slower again with `--iterationTime 200 --warmupCount 4 --iterationCount 8` before you believe it.

Open a pull request with the results. It's for the user to merge.

## 3. Release

1. Wait until the CI run on `main` passes for the merged commit. It publishes that commit as a preview to GitHub Packages. If the user wants the preview tried in other projects first, wait for that.
2. Start the release. It takes the newest commit on `main`, so check that it's the one you mean:

   ```bash
   gh api -X POST repos/kommundsen/Conjecture/actions/workflows/release.yml/dispatches -f ref=main -f 'inputs[version]=<version without v>'
   ```

   With the name of another branch as `ref`, it's a trial that publishes nothing.
3. The run repeats all checks with the final version. GitHub cancels `test (Mac, .NET 10)` when it has no free Mac. Then run the failed jobs again.
4. When `publish` waits, send the user the link to the run and ask them to approve it: **Review deployments**, `production`, **Approve and deploy**. After 30 days without an answer the run fails.

After the approval, the run creates the tag, publishes the packages and the GitHub release, and deploys the docs. If it fails after it created the tag, run the failed jobs again. If the workflow itself needs a fix and nothing is on nuget.org yet, merge the fix, ask the user to delete the tag on GitHub, and start again. If a package is already on nuget.org, release the next patch version.

A tag that someone pushes also starts `release.yml`, for when the way above doesn't work. Never push one without the user's explicit yes to that version.

## 4. Finish

1. Check that the run passes, and that all four packages are on nuget.org. That can take 45 minutes.
2. Open a pull request that sets `PackageValidationBaselineVersion` in `src/Directory.Build.props` to the new version, and deletes every `CompatibilitySuppressions.xml`. Check it with `dotnet restore src/ --no-http-cache` and `dotnet pack src/ -c Release`.
