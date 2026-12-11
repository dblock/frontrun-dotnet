<img src="https://raw.githubusercontent.com/dblock/frontrun-dotnet/master/assets/logo.svg" alt="Two chevrons, red then green, on a dark purple square" width="80">

# Frontrun

[![Test](https://github.com/dblock/frontrun-dotnet/actions/workflows/test.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/test.yml) [![Lint](https://github.com/dblock/frontrun-dotnet/actions/workflows/lint.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/lint.yml) [![Package](https://github.com/dblock/frontrun-dotnet/actions/workflows/package.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/package.yml) [![Coverage Status](https://coveralls.io/repos/github/dblock/frontrun-dotnet/badge.svg?branch=master)](https://coveralls.io/github/dblock/frontrun-dotnet?branch=master)

Run the .NET tests most likely to fail first, based on the code you changed and the tests that failed last time. For Ruby, see [frontrun-rb](https://github.com/dblock/frontrun-rb), and for JavaScript, [frontrun-js](https://github.com/dblock/frontrun-js).

Frontrun drops into xUnit v3, NUnit, and MSTest test projects. Add the package and keep running `dotnet test` as before. There is no separate step to build a coverage map, no command that picks the tests, and no service. Each normal run records what the next one needs.

```text
$ FRONTRUN_ONLY=affected dotnet test
frontrun: running 4 of 10 tests: 4 cover changed lines.
failed Shop.Tests.DiscountTests.TakesTenPercentOffLargerOrders (0ms)
```

![Frontrun running the likely xUnit tests first](https://raw.githubusercontent.com/dblock/frontrun-dotnet/master/demos/xunit/demo.gif)

The recording breaks a line, runs only the likely tests, then all the tests, and fixes it. The [demos](demos/README.md) for xUnit v3, NUnit, and MSTest let you run them yourself.

## Installation

Paste this into your coding agent:

```text
Install Frontrun in this project: read https://raw.githubusercontent.com/dblock/frontrun-dotnet/master/docs/agents.md and follow it.
```

To install manually:

You need the .NET 10 SDK or newer, Git, and a C# test project that targets .NET 10 or newer. Add the package for the test framework.

| Framework | Supported versions | Package |
| --------- | ------------------ | ------- |
| xUnit v3 | `>= 4.0.4, < 5` | `Frontrun.Xunit` |
| NUnit | `>= 4.0.1, < 6` | `Frontrun.NUnit` |
| MSTest | `>= 3.9.3, < 5` | `Frontrun.MSTest` |

```sh
dotnet add package Frontrun.Xunit
```

The package reference is the whole setup.

```xml
<PackageReference Include="Frontrun.Xunit" Version="0.1.0" />
```

## Usage

Start from a Git repository with a test project that passes `dotnet test`, and the package added as above.

1. Commit the package reference, so the working tree is clean.
2. Run the tests as before. This first full run on a clean working tree passes, and records which lines each test ran in `obj/frontrun` next to the test project.

   ```sh
   dotnet test
   ```

3. Change a line of code, then run only the tests that cover it.

   ```sh
   FRONTRUN_ONLY=likely dotnet test
   ```

   Frontrun says what it picked, and the tests that cover your change run and report as usual.

   ```text
   frontrun: running 4 of 10 tests: 4 cover changed lines.
   failed Shop.Tests.DiscountTests.TakesTenPercentOffLargerOrders (0ms)
   ```

4. Run every test. The tests that cover the change, are in a changed test file, or failed last time run first, and faster tests run first within each group.

   ```sh
   dotnet test
   ```

`FRONTRUN_ONLY=likely` runs the tests that cover a change, are in a changed test file, or failed recently. `FRONTRUN_ONLY=affected` skips the tests that only failed recently. A run with `FRONTRUN_ONLY` saves results but no coverage, so finish with a full `dotnet test` to record coverage for the next run.

When a change cannot be connected to tests, both run every test and say why, for example `frontrun: running every test because src/Shop/Shop.csproj always means a full run.`

Set `FRONTRUN=0` to turn Frontrun off for a run, or the MSBuild property `Frontrun` to `false` to leave it out of a build.

## Documentation

- [Installing With an Agent](docs/agents.md): the steps a coding agent follows to add Frontrun to a project.
- [GitHub Actions](docs/github-actions.md): save and restore the data Frontrun records in CI, and the shallow clone behavior.
- [Configuration](docs/configuration.md): `frontrun.json`, its keys and defaults, and the environment variables.
- [Limitations](docs/limitations.md): what Frontrun does not do, and when it runs every test.
- [Demos](demos/README.md): runnable xUnit v3, NUnit, and MSTest examples with recordings.

## Contributing

See [Contributing](CONTRIBUTING.md), [Design](DESIGN.md), [Releasing](RELEASING.md), [Security](SECURITY.md), and the [Changelog](CHANGELOG.md).

## License

[MIT](LICENSE)
