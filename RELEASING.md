# Releasing

The manually dispatched [Publish workflow](.github/workflows/publish.yml) releases the packages with [nuget-package-release](https://github.com/dblock/nuget-package-release) (`npr`). It publishes the `Frontrun`, `Frontrun.Xunit`, `Frontrun.NUnit`, and `Frontrun.MSTest` packages to NuGet with NuGet trusted publishing, so no API key is stored anywhere. Nothing has been published yet.

Publication, tags, GitHub Releases, authentication, trusted-publisher setup, and repository protection changes each require explicit authorization; this document does not grant it.

## Setup

1. On [nuget.org](https://www.nuget.org), add a trusted publishing policy under the account's **Trusted Publishing** settings. Choose yourself as the package owner and GitHub Actions as the provider, and enter repository owner `dblock`, repository `frontrun-dotnet`, workflow file `publish.yml`, and environment `release`. Select **Push** with **Push new packages and package versions**, and list `Frontrun` and `Frontrun.*` as the packages, which nuget.org accepts before they exist.
2. Set the repository variable `NUGET_USER` to the NuGet account name, for example with `gh variable set NUGET_USER --body <nuget-user>`. It is not a secret.
3. Create the `release` environment, limited to the default branch.

   ```sh
   gh api -X PUT repos/dblock/frontrun-dotnet/environments/release --input - <<'EOF'
   {"deployment_branch_policy": {"protected_branches": false, "custom_branch_policies": true}}
   EOF
   gh api -X POST repos/dblock/frontrun-dotnet/environments/release/deployment-branch-policies -f name=master -f type=branch
   ```

4. The workflow pushes the release commit, the tag, and the next version straight to `master`, so remove the `pull_request` rule from the default branch ruleset, and keep its force-push and deletion rules with no bypass actors. This lets every writer push to `master`, not only the workflow. Ordinary development still goes through PRs.

## Making a Release

1. Make sure `master` is green, that the `(Next)` section of the [Changelog](CHANGELOG.md) lists the changes, and that its version matches `Directory.Build.props`.
2. Dispatch the workflow from `master` with `gh workflow run publish.yml`. Pass `-f version=0.2.0` to release another version than the one in `Directory.Build.props`.
3. Watch it with `gh run watch`, then check the packages on NuGet, the `v<version>` tag, and the GitHub Release.

The `nuget-package-release` action in `publish.yml` runs `dotnet test` and packs once. It publishes those exact packages, tags `v<version>`, creates a GitHub Release from the changelog entries, and starts the next patch version. The settings are in `npr.json`, and `build/Release` is the runner whose hook sets the Frontrun package versions in the README, so the release commit documents the version it releases. Update `Directory.Packages.props` and the action version in `publish.yml` together when moving to a newer `nuget-package-release`. The workflow uses the action in its own job, not the reusable workflow, because nuget.org accepts a trusted publishing token only when the calling repository's own workflow file publishes.

To try the release steps on your machine without publishing, run `dotnet run --project build/Release -- prepare` on a clean default branch that matches its remote. It tests, packs, and creates the release commit and tag locally, so undo them afterwards.

## Recovery

A failed run can be started again. It reuses the packages that NuGet already has and does not publish twice. The run keeps its packages and a Git bundle as the `npr-release-<run>-<attempt>` workflow artifact. See the [nuget-package-release documentation](https://github.com/dblock/nuget-package-release/blob/v0.1.0/docs/github-actions.md) for details. NuGet may take a while to list a version after it accepts it.
