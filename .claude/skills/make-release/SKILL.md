---
name: make-release
description: >
  Run the full release preparation checklist for Conjecture: promote PublicAPI files,
  update CHANGELOG, run tests, run benchmarks, check breaking changes, then output the
  commit message and tag commands. Use whenever the user wants to cut a new release.
  Triggers on "make-release", "prepare release", "cut a release", or "/make-release <version>".
---

# make-release

Prepare a Conjecture release. Run every step in order — stop and report if anything fails.

## Input

`/make-release <version>` — e.g. `/make-release v0.7.0-alpha.1`

The version must start with `v` and follow the project's MinVer tag convention.

## Steps

### 1. Create a release branch

```bash
git checkout -b release/<version>
```

e.g. `release/v0.7.0-alpha.1`. All subsequent changes are made on this branch.

### 2. Promote PublicAPI files

Find every `src/**/PublicAPI.Unshipped.txt` that contains more than just `#nullable enable`.

For each such file:
1. Read its entries (all lines after `#nullable enable`).
2. Append those entries to the matching `PublicAPI.Shipped.txt`.
3. Reset `Unshipped.txt` to exactly:
   ```
   #nullable enable
   ```

### 3. Update CHANGELOG.md

Open `CHANGELOG.md` and:
1. Replace the `## [Unreleased]` heading with `## [<version stripped of leading v>] — <today's date YYYY-MM-DD>`.
2. Insert a new empty `## [Unreleased]` section (with a blank line and `---` separator) above it.
3. Under the new version heading, summarise the public API additions drawn from the Unshipped entries you just promoted — group by project (`Core`, `Xunit.V3`, `NUnit`, `MSTest`) using bullet points. Keep it human-readable, not a raw API dump.

### 4. Run tests

```bash
dotnet test src/
```

- If the build fails, stop immediately and report the errors.
- If any test fails, stop immediately and report the failures.
- On success, report the total passed/skipped counts per assembly.

### 5. Run benchmarks (sanity check — not a hard gate)

Benchmarks take 30+ minutes. Run them in the background and poll for progress.

**5a. Start benchmarks in the background** using `run_in_background: true`:

```bash
cd src/Conjecture.Benchmarks && dotnet run -c Release -- --filter "*" --job short
```

**5b. Poll with Monitor every 30 seconds** — pass the background command's output path to Monitor and report progress to the user each time a new benchmark completes (look for lines like `| Method |` table rows or `// * Summary *` in the output). Keep reporting until the process finishes.

**5c. Once complete:**
- Summarise results: ops/sec and allocated bytes per operation for each benchmark.
- Flag any benchmark generating < 100k ops/sec or allocating > 1 KB/op as worth reviewing.
- Tell the user the results and ask whether to continue if anything looks regressed.

### 6. Check the breaking changes

`dotnet pack src/ -c Release -o /tmp/packages` compares the packages with the previous release. Check that every entry in a `CompatibilitySuppressions.xml` is in `CHANGELOG.md`.

### 7. Output the release commit message

Print a ready-to-copy commit message — do NOT commit:

```
Prepares <version> release

- Promotes PublicAPI.Unshipped → PublicAPI.Shipped across all packages
- Updates CHANGELOG for <version>
```

### 8. Publish branch and open PR

After the user commits:

1. Push the branch:
   ```bash
   git push -u origin release/<version>
   ```
2. Open a PR against `main` using the repo's PR template (`.github/pull_request_template.md`). Read the template first, then fill it in with the release context:
   ```bash
   gh pr create --base main --head release/<version> --title "Release <version>" --body "$(cat <<'EOF'
   <filled-in template>
   EOF
   )"
   ```
3. Output the PR URL.

### 9. Output the tag commands

Once the PR is merged, wait until all checks on `main` pass. The slowness check runs on an Intel Mac only there, not on pull requests. For Apple silicon, start the CI workflow by hand on `main` (`gh workflow run ci.yml --ref main`) and wait for `slowness (macos-latest)`. If GitHub cancelled it because no Mac was free, run it again. Then print the commands to tag and trigger the release workflow:

```bash
git checkout main
git pull origin main
git tag <version>
git push origin <version>
```

Once the packages are on nuget.org, open a PR that sets `PackageValidationBaselineVersion` in `src/Directory.Build.props` to <version> and deletes every `CompatibilitySuppressions.xml`.

Remind the user: pushing the tag triggers the GitHub Actions `release.yml` workflow — build → test → pack → NuGet push → GitHub Release (with auto-generated release notes).

## Guidelines

- Never commit or tag — committing, merging, and tagging are the user's responsibility. The skill pushes the branch and opens the PR.
- Never skip a step even if the user says "just do the important bits".
- If tests fail, do not proceed to benchmarks.
