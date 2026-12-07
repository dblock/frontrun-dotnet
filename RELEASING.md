# Releasing

This document is provisional. Release automation does not exist yet, and nothing has been published to NuGet.

Releases will publish the `Frontrun` packages to NuGet from GitHub Actions through NuGet trusted publishing, so no API key is stored anywhere. Publication, tags, GitHub Releases, authentication, trusted-publisher setup, and repository protection changes each require explicit authorization; this document does not grant it.

## Steps

1. Make sure the version in `Directory.Build.props` matches the `(Next)` heading in the [Changelog](CHANGELOG.md), and that it has not been published.
2. Run `dotnet test`, `npm run lint`, and the package validation in [Contributing](CONTRIBUTING.md) on `master`.
3. Pack once with `dotnet pack -c Release -o artifacts/package`, validate those exact packages, and publish the same files.
4. Verify each package on NuGet, then tag the release commit as `v<version>` and create a GitHub Release.
5. Change the changelog heading to the release date, and start the next `(Next)` section and version.
