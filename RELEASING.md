# Releasing

The manually dispatched [Release workflow](.github/workflows/release.yml) publishes the `Frontrun`, `Frontrun.Xunit`, `Frontrun.NUnit`, and `Frontrun.MSTest` packages to NuGet with NuGet trusted publishing, so no API key is stored anywhere. Nothing has been published yet.

Publication, tags, GitHub Releases, authentication, trusted-publisher setup, and repository protection changes each require explicit authorization; this document does not grant it.

## Setup

1. On [nuget.org](https://www.nuget.org), add a trusted publishing policy under the account's **Trusted Publishing** settings, for repository owner `dblock`, repository `frontrun-dotnet`, workflow file `release.yml`, and environment `release`.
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
2. Dispatch the workflow from `master` with `gh workflow run release.yml`. Pass `-f version=0.2.0` to release another version than the one in `Directory.Build.props`.
3. Watch it with `gh run watch`, then check the packages on NuGet, the `v<version>` tag, and the GitHub Release.

The workflow runs on `master` only, one release at a time:

1. `scripts/release.cs prepare` dates the `(Next)` section, removes its placeholder, sets the version in `Directory.Build.props` and in the README package references, and writes the section's entries as release notes. It fails when the section has no entries.
2. It fails when the tag exists or any package version is already on NuGet.
3. It runs `dotnet test` and `npm run lint`, packs once, and checks the packages with `scripts/check-package.cs`.
4. It commits `Preparing for release, <version>.`, tags `v<version>`, and keeps the packages as a workflow artifact.
5. It logs in to NuGet with `NuGet/login` and pushes the same packages.
6. It pushes the commit and the tag together, and creates a GitHub Release with the notes and the packages.
7. `scripts/release.cs next` starts the next patch version and its `(Next)` section, which it commits as `Preparing for next development iteration, <version>.` and pushes.

## Recovery

Nothing reaches GitHub before NuGet accepts the packages. If a run fails before publishing, fix the cause on `master` and run it again.

If NuGet accepted only some packages, or a later step failed, do not run the workflow again, since NuGet versions cannot be replaced. Download the packages from the run's artifact, push the missing ones with `dotnet nuget push`, and finish the remaining steps by hand: run `dotnet run scripts/release.cs prepare <version>`, commit, tag, push both, create the GitHub Release, and start the next version with `dotnet run scripts/release.cs next`. NuGet may take a while to list a version after it accepts it.
