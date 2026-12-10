# Contributing

Read [Design](DESIGN.md) and [Automated Contributor Instructions](AGENTS.md) before changing code.

## Setup and Validation

Requirements:

- The .NET SDK from `global.json`, 10.0.100 or newer.
- Node.js `26.14.0` from `.nvmrc`, for documentation lint.

Packages support test projects on .NET 10 and newer. Verify and prefer current stable releases when selecting or updating dependencies, tools, and GitHub Actions. Keep the supported runtime floor separate from development tool requirements.

```sh
npm ci
dotnet test
npm run lint
dotnet test --coverage --coverage-settings coverage.xml --coverage-output-format cobertura --coverage-output coverage.cobertura.xml
dotnet pack -c Release -o artifacts/package
dotnet run scripts/check-package.cs artifacts/package
dotnet run scripts/check-demos.cs artifacts/package
```

Run `dotnet test` and `npm run lint` before every push, including PR updates. With only a newer .NET runtime installed, set `DOTNET_ROLL_FORWARD=Major` to run the .NET 10 tests on it; CI tests .NET 10 and 11 separately.

`npm run lint` runs three checks:

- `npm run lint:code` checks C# formatting and code style with `dotnet format --verify-no-changes`. Builds also treat warnings as errors.
- `npm run lint:markdown` checks Markdown structure, links, title-case headings, single-line paragraphs, and US English spelling with software terms and the reviewed `.spellcheck.txt`. Fix typos rather than adding them to the vocabulary.
- `npm run lint:docs` runs `scripts/check-docs.cs`, which checks examples in Markdown against the code:
  - XML and JSON examples must parse.
  - Frontrun package references must name a packed package at the latest released version, or at the next version before the first release.
  - Every `FRONTRUN` variable, and every value a variable is set to, must appear as a string literal in `src`.

Keep Markdown paragraphs on one source line. Use title case for Markdown headings and for YAML workflow, job, and step display names, preserving proper names, acronyms, identifiers, and expressions. YAML display names are a convention without a checker.

Continuous integration has these conventions:

- Test, Lint, and Package are separate GitHub Actions workflows with least-privilege permissions, NuGet and npm caching, and a concurrency group that cancels superseded pull request runs.
- Keep the NuGet cache. A warm cache saves 10 to 20 seconds on macOS and Windows, and about as much as it costs on Linux. A pull request can read only the caches of its own branch and `master`, so a stacked pull request misses on its first run.
- Single runs of the same commit vary by tens of seconds, mostly on Windows. Compare steps across several runs before changing a workflow for speed, and keep only changes that measurably help.
- The manually dispatched Publish workflow calls `nuget-package-release`, which runs one release at a time and never cancels one. See [Releasing](RELEASING.md).
- Each matrix uses one `matrix.entry` array of explicit inline combinations, without `include` or `exclude`.
- Test runs on .NET 10 and 11, and on Linux, macOS, and Windows, and reports coverage to Coveralls.
- Package packs the packages once and validates those exact files.
- Benchmarks runs the quick benchmark profile and posts its tables to the job summary.
- No Danger checks are configured.

## Tests

Tests live in `test/` and use xUnit v3 on Microsoft.Testing.Platform. `test/Frontrun.Tests` covers the framework-neutral runtime, the instrumentation, and the adapters:

- The instrumentation tests rewrite a copy of `test/Fixtures/Sample`, load it, and check the lines each call records, so line numbers in its `Shop.cs` matter.
- The xUnit adapter tests build the [Shop xUnit fixture](test/Fixtures/ShopXunit/README.md) once as an xUnit v3 project in a temporary Git repository, against the built Frontrun assemblies and targets. Each test changes the code, runs the test executable in a subprocess, and checks the order the tests ran in and the output.
- The NUnit adapter tests do the same with the [Shop NUnit fixture](test/Fixtures/ShopNUnit/README.md), built with the latest NUnit on Microsoft.Testing.Platform. The Test workflow also runs them on NUnit 4.0.1 and 4.6.1, through an environment variable that the fixture reads in `NUnitAdapterTests.cs`.
- The MSTest adapter tests do the same with the [Shop MSTest fixture](test/Fixtures/ShopMSTest/README.md), built with the latest MSTest on Microsoft.Testing.Platform, and with MSTest 3.9.3 on Microsoft.Testing.Platform and on VSTest. The Test workflow also runs them on MSTest 4.3.0 and 3.11.1, through environment variables that the fixtures read in `MSTestAdapterTests.cs`.
- `test/Frontrun.Tests/ShopProject.cs` builds the Shop fixtures.
- The script tests run `scripts/check-docs.cs` on small copies of the repository files in temporary folders.
- `scripts/check-package.cs` builds a library and test projects that install the packed packages from a local feed. It checks that only the test output's copy of the library is instrumented, and that an xUnit v3 project with `Frontrun.Xunit`, an NUnit project with `Frontrun.NUnit`, and an MSTest project with `Frontrun.MSTest`, on the oldest supported NUnit and on MSTest 4.3 and 3.9.3, record coverage.

Tests follow these rules:

- Add focused behavioral tests for new or fixed behavior, including errors and edge cases.
- Prefer real `dotnet test` subprocesses and installed-package fixtures over mocks.
- Aim for coverage close to 100% of runtime code. Inspect line and branch coverage with the coverage command above, which leaves out generated code through `coverage.xml`.
- Report coverage gaps rather than adding trivial assertions or excluding real code.
- Use `example.com` addresses in fixtures.

## Demos

`demos/` has a demo for each test framework: a small shop with ten tests. Each demo restores Frontrun from the packages packed into `artifacts/package`, through `demos/nuget.config`. See the [demos](demos/README.md) for the steps.

`scripts/check-demos.cs` runs the steps in each demo's README against a copy of the demos in a new Git repository, with the packed packages. It checks that the likely tests are the ones that cover a broken line or are in a changed test file, that full runs put them first with xUnit and NUnit and keep MSTest's order, and that every Frontrun message is in the demo's README. The Package workflow runs it after packing.

Each demo's `demo.gif` and `demo.mp4` are recorded with [VHS](https://github.com/charmbracelet/vhs) from its `demo.tape`. When a change alters the demo output, pack Frontrun, commit the change, run `vhs demo.tape` in each demo's folder, and update the output in the demo's README. Frontrun treats uncommitted files as changes, so record from a clean tree. Then shrink the new recordings once with `dotnet run scripts/shrink-demos.cs`, which needs [ffmpeg](https://ffmpeg.org) and [gifsicle](https://www.lcdf.org/gifsicle/). It drops repeated video frames and compresses each GIF without visible loss. Shrinking a file again loses quality, so run it only on new recordings.

## Benchmarks

`bench/Frontrun.Benchmarks` uses [BenchmarkDotNet](https://benchmarkdotnet.org). It generates seeded Git repositories in a temporary folder, with a library, xUnit v3 tests, coverage, and history, and deletes them at the end.

```sh
dotnet run -c Release --project bench/Frontrun.Benchmarks
BENCH_PROFILE=quick dotnet run -c Release --project bench/Frontrun.Benchmarks
dotnet run -c Release --project bench/Frontrun.Benchmarks -- --filter '*PhaseBenchmarks*'
```

- `PhaseBenchmarks` times each phase in process at 100, 1,000, and 5,000 tests: reading the data, indexing the coverage, loading the plan, ranking, recording one test, and writing the baseline.
- `RunBenchmarks` builds the generated project and times whole runs at 100 and 1,000 tests: without Frontrun, recording a baseline, ordering by a change, and with `FRONTRUN_ONLY=affected`. It also times instrumenting the library.
- `BENCH_PROFILE=quick` runs fewer sizes and iterations. CI runs it once and posts the tables to the job summary, without thresholds, because runners vary.
- Before timing, each benchmark checks its results: the plan finds the tests that call the changed methods, they run first, and recording finds the lines a test ran. A failed check fails the benchmark and the command.
- Results are in `artifacts/benchmarks/results`.

To compare a change, run the same command on the base branch and on the change on the same idle machine, alternating several times, and compare medians.

## Pull Requests

- Work on a `<username>/<topic>` topic branch, such as `dblock/implementation`, in the main checkout. Use a sibling worktree only for work that runs in parallel.
- Split multiple changes into small stacked PRs, each targeting the branch below it, and register stacks with `gh stack link`.
- Keep each PR to one coherent commit relative to its base. Amend task-owned branches and push with `--force-with-lease`. Never force-push `master`.
- PRs are merged with rebase merges only. Do not merge without approval.
- Update affected documentation.
- Add a changelog entry for features, improvements, and fixes, but not minor typos, as `- [#123](https://github.com/dblock/frontrun-dotnet/pull/123): Description - [@username](https://github.com/username).`, above `- Your contribution here.` in the Next section, oldest first. Verify the PR number after opening and correct the entry if needed.
- Features increment the minor version in `Directory.Build.props` in the same PR, resetting patch while in `0.x`; keep an unreleased version unchanged.
- Use closing issue references, include an AI co-author trailer in AI-assisted commits, and disclose AI authorship in AI-written PR descriptions and comments.

See [Releasing](RELEASING.md).
