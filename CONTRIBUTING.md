# Contributing to Conjecture

Thank you for your interest in contributing!

## Prerequisites

- .NET 10 SDK
- An editor with EditorConfig support

## Build & Test

```bash
dotnet build src/
dotnet test src/
dotnet test src/ --filter "FullyQualifiedName~SomeTest"
```

## Development Workflow

This project uses TDD. Each feature follows **Red → Green → Refactor**:

1. Write a failing test that describes the desired behavior.
2. Write the minimal production code to make it pass.
3. Refactor without changing observable behavior, keeping tests green.

## Submitting Changes

1. Fork the repository and create a branch from `main`.
2. Suggested branch prefixes: `feat/`, `fix/`, `chore/`, `docs/`.
3. Ensure all tests pass (`dotnet test src/`).
4. Open a pull request against `main` with a clear description.

## Try a preview

Every merge to `main` publishes the packages to [GitHub Packages](https://github.com/kommundsen?tab=packages&repo_name=Conjecture), with a version such as `0.47.0-preview.12`. GitHub asks for a token to install them, also when they are public. It must be a [personal access token (classic)](https://github.com/settings/tokens) with the scope `read:packages`.

Put the token in the environment variable `GITHUB_PACKAGES_TOKEN`, and add this `nuget.config` next to your solution:

```xml
<configuration>
  <packageSources>
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <add key="conjecture-previews" value="https://nuget.pkg.github.com/kommundsen/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
    <packageSource key="conjecture-previews">
      <package pattern="Conjecture.*" />
    </packageSource>
  </packageSourceMapping>
  <packageSourceCredentials>
    <conjecture-previews>
      <add key="Username" value="YOUR_GITHUB_NAME" />
      <add key="ClearTextPassword" value="%GITHUB_PACKAGES_TOKEN%" />
    </conjecture-previews>
  </packageSourceCredentials>
</configuration>
```

This takes the Conjecture packages only from the previews. Remove the file, or the source, to go back to the releases.

If your network only allows some hosts, allow `nuget.pkg.github.com` and `nugetregistryv2prod.blob.core.windows.net`. GitHub sends the packages from the second one.

## License

By submitting a contribution you agree that your changes will be licensed under the [Mozilla Public License 2.0](LICENSE.txt) (source code) and [MIT](LICENSE-MIT.txt) (NuGet packages), consistent with the rest of the project.
