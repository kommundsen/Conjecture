# 0086. Publish previews on every merge, and release from GitHub

**Date:** 2026-12-29
**Status:** Accepted

## Context

A release started with a version tag that was pushed from one computer. The projects that try Conjecture could only do so after a release, so what they found needed another release.

## Decision

- **Every merge to `main` publishes a preview to GitHub Packages,** after all checks pass. Other projects try that instead of a release.
- **A preview counts the commits since the last minor release,** such as `0.47.0-preview.12` after `0.46.0`. A patch release doesn't start a new count. Otherwise two previews could get the same version. After 0.47.0 comes 1.0.0, so the previews are `1.0.0-preview.N` until then (since 2026-12-31).
- **A release starts by hand on GitHub** (`release.yml`), with the version as input. It runs all checks on packages with the final version, and then waits for an approval: the environment `production` has a required reviewer. The packages that passed are the ones that are published.
- **It stops if the environment has no reviewer.** GitHub would publish without waiting then, and nothing else would show it.
- **The tag comes after the approval and before the packages.** A version on nuget.org can't be taken back, so it must always have its tag.
- **The docs are part of the same run.** A tag that a workflow creates doesn't start other workflows.
- **A pushed tag still works.** It runs the same jobs.

## Consequences

- A release needs a green Windows run, where the tag only needed Linux. It also needed a Mac until 2026-12-30, but GitHub often had none free.
- GitHub Packages asks for a token to install a package, also a public one. That is fine for a few projects, but not for everyone.
- The approval can't tell a person from a program that uses their GitHub account.
- MinVer (ADR 0001) still gives the version of a local build. In CI the workflow sets it.

## Alternatives Considered

- **Publish the preview itself to nuget.org.** The version is inside the package, so it has to be packed again.
- **Previews on nuget.org.** They need no token, but every merge would add a version that can't be deleted, and the publishing would need no approval.
- **A separate staging environment.** A library doesn't run anywhere, so it would add nothing to the previews.
- **Release on every merge of a new changelog section.** The merge and the approval would then be two questions about the same thing, and a release couldn't wait until a preview was tried.
