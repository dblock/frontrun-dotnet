# Frontrun

[![Test](https://github.com/dblock/frontrun-dotnet/actions/workflows/test.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/test.yml) [![Lint](https://github.com/dblock/frontrun-dotnet/actions/workflows/lint.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/lint.yml) [![Package](https://github.com/dblock/frontrun-dotnet/actions/workflows/package.yml/badge.svg)](https://github.com/dblock/frontrun-dotnet/actions/workflows/package.yml) [![Coverage Status](https://coveralls.io/repos/github/dblock/frontrun-dotnet/badge.svg?branch=master)](https://coveralls.io/github/dblock/frontrun-dotnet?branch=master)

Run the .NET tests most likely to fail first, based on the code you changed and the tests that failed last time. For Ruby, see [frontrun-rb](https://github.com/dblock/frontrun-rb), and for JavaScript, [frontrun-js](https://github.com/dblock/frontrun-js).

Frontrun will drop into xUnit v3, NUnit, and MSTest test projects. Add the package and keep running `dotnet test` as before. There is no separate step to build a coverage map, no command that picks the tests, and no service. Each normal run records what the next one needs.

## Installation

Frontrun is not published yet. It will require .NET 10 or newer, Git, and one of xUnit v3 4, NUnit 4 or 5, or MSTest 4.

## Usage

Usage is not implemented yet. See [Design](DESIGN.md) for the agreed design.

## Contributing

See [Contributing](CONTRIBUTING.md), [Design](DESIGN.md), [Releasing](RELEASING.md), [Security](SECURITY.md), and the [Changelog](CHANGELOG.md).

## License

[MIT](LICENSE)
