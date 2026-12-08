<img src="https://raw.githubusercontent.com/dblock/frontrun-dotnet/master/assets/logo.svg" alt="Two chevrons, red then green, on a dark purple square" width="160">

# Frontrun

[![Test](https://github.com/dblock/frontrun-dotnet/actions/workflows/test.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/test.yml) [![Lint](https://github.com/dblock/frontrun-dotnet/actions/workflows/lint.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/lint.yml) [![Package](https://github.com/dblock/frontrun-dotnet/actions/workflows/package.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/package.yml) [![Coverage Status](https://coveralls.io/repos/github/dblock/frontrun-dotnet/badge.svg?branch=master)](https://coveralls.io/github/dblock/frontrun-dotnet?branch=master)

Run the .NET tests most likely to fail first, based on the code you changed and the tests that failed last time. For Ruby, see [frontrun-rb](https://github.com/dblock/frontrun-rb), and for JavaScript, [frontrun-js](https://github.com/dblock/frontrun-js).

Frontrun will drop into xUnit v3, NUnit, and MSTest test projects. Add the package and keep running `dotnet test` as before. There is no separate step to build a coverage map, no command that picks the tests, and no service. Each normal run records what the next one needs.

## Installation

Frontrun is not published yet. It will require .NET 10 or newer, Git, and one of xUnit v3 4, NUnit 4 or 5, or MSTest 4.3 or newer.

## Usage

Add `Frontrun.Xunit` to an xUnit v3 test project, `Frontrun.NUnit` to an NUnit test project, or `Frontrun.MSTest` to an MSTest test project.

```xml
<PackageReference Include="Frontrun.Xunit" Version="0.1.0" />
```

```xml
<PackageReference Include="Frontrun.NUnit" Version="0.1.0" />
```

```xml
<PackageReference Include="Frontrun.MSTest" Version="0.1.0" />
```

Run the tests as before. A full run on a clean commit records which lines each test ran. The next run puts the tests that cover your changes, and the tests that failed recently, first.

```sh
dotnet test
```

Set `FRONTRUN_ONLY=likely` to run only the tests that cover a change or failed recently, or `FRONTRUN_ONLY=affected` to run only the tests that cover a change. Set `FRONTRUN=false` to turn Frontrun off for a run. MSTest has no way to change the order of tests, so with MSTest Frontrun keeps MSTest's order and only picks tests with `FRONTRUN_ONLY`.

```sh
FRONTRUN_ONLY=likely dotnet test
```

## Contributing

See [Contributing](CONTRIBUTING.md), [Design](DESIGN.md), [Releasing](RELEASING.md), [Security](SECURITY.md), and the [Changelog](CHANGELOG.md).

## License

[MIT](LICENSE)
