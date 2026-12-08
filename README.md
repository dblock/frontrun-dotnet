<img src="https://raw.githubusercontent.com/dblock/frontrun-dotnet/master/assets/logo.svg" alt="Two chevrons, red then green, on a dark purple square" width="160">

# Frontrun

[![Test](https://github.com/dblock/frontrun-dotnet/actions/workflows/test.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/test.yml) [![Lint](https://github.com/dblock/frontrun-dotnet/actions/workflows/lint.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/lint.yml) [![Package](https://github.com/dblock/frontrun-dotnet/actions/workflows/package.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/package.yml) [![Coverage Status](https://coveralls.io/repos/github/dblock/frontrun-dotnet/badge.svg?branch=master)](https://coveralls.io/github/dblock/frontrun-dotnet?branch=master)

Run the .NET tests most likely to fail first, based on the code you changed and the tests that failed last time. For Ruby, see [frontrun-rb](https://github.com/dblock/frontrun-rb), and for JavaScript, [frontrun-js](https://github.com/dblock/frontrun-js).

Frontrun drops into xUnit v3, NUnit, and MSTest test projects. Add the package and keep running `dotnet test` as before. There is no separate step to build a coverage map, no command that picks the tests, and no service. Each normal run records what the next one needs.

```text
$ FRONTRUN_ONLY=affected dotnet test
frontrun: running 2 of 4 tests: 2 cover changed lines.
failed Shop.Tests.DiscountTests.TakesTenPercentOffLargeOrders (10ms)
```

![Frontrun running the likely xUnit tests first](https://raw.githubusercontent.com/dblock/frontrun-dotnet/master/demos/xunit/demo.gif)

The recording breaks a line, runs only the likely tests, then all the tests, and fixes it. See the [demos](demos/README.md) for xUnit v3, NUnit, and MSTest to run them yourself.

## Installation

Frontrun requires the .NET 10 SDK or newer, Git, and a C# test project that targets .NET 10 or newer. Add the package for the test framework.

| Framework | Versions | Package |
| --------- | -------- | ------- |
| xUnit v3 | `>= 4.0, < 5` | `Frontrun.Xunit` |
| NUnit | `>= 4.0, < 6` | `Frontrun.NUnit` |
| MSTest | `>= 4.3, < 5` | `Frontrun.MSTest` |

```sh
dotnet add package Frontrun.Xunit
```

The package reference is the whole setup.

```xml
<PackageReference Include="Frontrun.Xunit" Version="0.1.0" />
```

## Usage

Run the tests as before.

```sh
dotnet test
```

The first full run on a clean working tree records which lines each test ran. Later runs compare the working tree with that commit, and run first the tests that cover changed lines, the tests in changed test files, and the tests that failed in the last run. Within each group, faster tests run first.

To run only some tests, set `FRONTRUN_ONLY`.

- `FRONTRUN_ONLY=likely` runs the tests that cover a change, are in a changed test file, or failed recently.
- `FRONTRUN_ONLY=affected` runs the tests that cover a change or are in a changed test file, and skips the tests that only failed recently.

```sh
FRONTRUN_ONLY=likely dotnet test
```

When a change cannot be connected to tests, both run every test and say why, for example `frontrun: running every test because src/Shop/Shop.csproj always means a full run.` A run with `FRONTRUN_ONLY` saves test results but no coverage, so finish with a full `dotnet test` to record coverage for the next run.

Set `FRONTRUN=false` to turn Frontrun off for a run, or the MSBuild property `Frontrun` to `false` to leave it out of a build.

## GitHub Actions

Frontrun keeps its data in `obj/frontrun` in each test project. Restore it before the tests and save it even when they fail. This workflow runs the likely tests first, and when they pass, runs every test, which records coverage for the next build.

```yaml
steps:
  - uses: actions/checkout@v7
  - uses: actions/setup-dotnet@v6
    with:
      dotnet-version: 10.0.x
  - uses: actions/cache/restore@v6
    with:
      path: '**/obj/frontrun'
      key: frontrun-${{ github.run_id }}-${{ github.run_attempt }}
      restore-keys: frontrun-
  - run: dotnet test
    env:
      FRONTRUN_ONLY: likely
  - run: dotnet test
  - uses: actions/cache/save@v6
    if: always()
    with:
      path: '**/obj/frontrun'
      key: frontrun-${{ github.run_id }}-${{ github.run_attempt }}
```

The baseline commit must be reachable. Frontrun fetches it when a shallow clone lacks it, so the default `actions/checkout` depth works.

## Configuration

Frontrun needs no configuration. To change it, add `frontrun.json` next to the test project file. Every key is optional.

```json
{
  "dir": "obj/frontrun",
  "record": true,
  "failedRuns": 1,
  "ignore": ["**/*.md", "docs/**"],
  "fullRun": ["*.csproj", "*.props", "*.targets", "global.json"]
}
```

| Key | Default | Description |
| --- | ------- | ----------- |
| `dir` | `obj/frontrun` | The data folder, relative to the test project. |
| `record` | `true` | Whether full runs record coverage. |
| `failedRuns` | `1` | How many recent runs count when a test failed recently. |
| `ignore` | `**/*.md`, `docs/**` | Changed paths that never affect tests. |
| `fullRun` | MSBuild, NuGet, and test configuration files | Changed paths that run every test. |

The default `fullRun` paths are `*.csproj`, `*.fsproj`, `*.vbproj`, `*.sln`, `*.slnx`, `*.props`, `*.targets`, `global.json`, `nuget.config`, `packages.lock.json`, `dotnet-tools.json`, `.editorconfig`, `*.globalconfig`, `*.runsettings`, `testconfig.json`, and `xunit.runner.json`. Setting `ignore` or `fullRun` replaces the defaults. Globs match paths relative to the repository root, ignoring case. A glob without `/` matches a file name in any folder, `*` stays within a folder, and `**` crosses folders. A change to `frontrun.json` itself always runs every test.

Environment variables override the file for one run.

| Variable | Values | Description |
| -------- | ------ | ----------- |
| `FRONTRUN` | `1` or `0` | Turns Frontrun on or off. |
| `FRONTRUN_ONLY` | `likely` or `affected` | Runs only some tests. |
| `FRONTRUN_RECORD` | `1` or `0` | Overrides `record`. |
| `FRONTRUN_DIR` | a path | Overrides `dir`. |
| `FRONTRUN_FAILED_RUNS` | a number | Overrides `failedRuns`. |
| `FRONTRUN_CONFIG` | a path | Reads this file instead of `frontrun.json`. |

Booleans also accept `true`, `yes`, and `on`, or `false`, `no`, and `off`. An invalid setting prints a warning, and the run keeps the framework's own order.

## Limitations

- MSTest has no way to change the order of tests, so with MSTest Frontrun keeps MSTest's order and only picks tests with `FRONTRUN_ONLY`.
- Coverage is recorded only by a full run of every test, on a clean working tree, when every test passed. A run with a filter, with `FRONTRUN_ONLY`, or with uncommitted changes saves results only.
- Frontrun instruments the assemblies of project references that have a portable PDB, and not NuGet packages. A change to a line that no test ran, such as a signature, a field, or code that runs outside tests, runs every test.
- A new source file, a change to a file that is not C#, and a rename run every test. Changes to only blank lines and comments in C# files are ignored.
- Constants are inlined into their callers, so a change to a constant runs every test.
- A project that sets its own xUnit test framework or orderers, or its own MSTest test filter, gets duplicate attribute error CS0579 and must set `Frontrun` to `false`.
- Each test project keeps its own data. Data from sharded or parallel CI jobs is not merged.
- Data recorded on another .NET major version is not used.

## Contributing

See [Contributing](CONTRIBUTING.md), [Design](DESIGN.md), [Releasing](RELEASING.md), [Security](SECURITY.md), and the [Changelog](CHANGELOG.md).

## License

[MIT](LICENSE)
