# Design

Frontrun orders and selects tests inside a project's own xUnit v3, NUnit, or MSTest run, so the tests most likely to fail run first. It is not a test runner, a remote service, or a test sharding tool. It ports the design of [frontrun-rb](https://github.com/dblock/frontrun-rb) and [frontrun-js](https://github.com/dblock/frontrun-js). This document records the current design and its rationale. See the [README](README.md) and the pages in `docs/` for user-facing options and limitations.

## Goals

- Run the tests most likely to fail first: tests that cover changed lines, tests in changed test files, and tests that failed recently.
- Optionally run only those tests with `FRONTRUN_ONLY`, and run every test when a change cannot be connected to tests.
- Record what the next run needs during normal `dotnet test` runs, with no separate step to build a coverage map.

## Non-goals

These are out of scope for the first version:

- A `dotnet frontrun` tool with `status` and `list` commands. It is planned next.
- TUnit, .NET Framework test projects, and runtimes older than .NET 10.
- Comment detection for F# and Visual Basic. Any change in those files counts.
- Merging data from parallel or sharded runs, and remote data stores.
- Running tests, splitting them across machines, or replacing the test runner.

## Alternatives

Several .NET tools select tests from a change, and none of them orders tests inside the runner. Each wraps `dotnet test` as a separate command and passes it a filter.

- [dotnet-tia](https://github.com/SebHenn/dotnet-tia) walks a Roslyn reference graph from changed symbols to tests. It records no coverage; its documentation explains that Coverlet and Microsoft.CodeCoverage cannot attribute hits to single tests.
- [TestDetta](https://github.com/selcukgural/TestDetta) rewrites assemblies with Mono.Cecil and records which methods each test class runs, in a separate `td record` step that runs tests one at a time.
- [TestTrace](https://github.com/matt-storey/testtrace) compares IL hashes of two builds with a static call graph.

Frontrun records per-test line coverage during normal runs, keeps the project's parallelism, and orders the whole suite, so a normal run with no filter still fails fast.

## Runtime

Test projects must target .NET 10 or newer and use xUnit v3 `>=4.0.4 <5`, NUnit `>=4.0.1 <6`, or MSTest `>=3.9.3 <5`, on VSTest or Microsoft.Testing.Platform. The MSBuild task targets `netstandard2.0`, so that both `dotnet build` and Visual Studio's MSBuild load it.

## Packages

- `Frontrun` holds the framework-neutral runtime, which targets .NET 10, and the MSBuild task and targets that instrument code.
- `Frontrun.Xunit`, `Frontrun.NUnit`, and `Frontrun.MSTest` each depend on `Frontrun` and on their framework.

Adding a framework package to a test project is the whole setup. Its MSBuild targets generate the assembly attribute that hooks the framework. Setting the MSBuild property `Frontrun` to `false` turns this off. The `Frontrun` targets also record the test project's folder in an `AssemblyMetadata` attribute named `Frontrun.ProjectDirectory`, so that the adapter finds `frontrun.json` and the data folder at run time.

## xUnit

`Frontrun.Xunit` supports xUnit v3 4. Its targets register `FrontrunTestFramework` with `TestFramework`, and `FrontrunOrderer` as the collection, class, method, and test case orderer. A project that sets one of these assembly attributes itself gets a duplicate attribute error, CS0579, and must set `Frontrun` to `false`.

- `FrontrunTestFramework` derives from `XunitTestFramework`. Its executor loads the plan for the discovered test cases, drops those that `FRONTRUN_ONLY` skips, and runs the rest.
- A run is full when it runs every test case that discovery finds without filters. The executor discovers the assembly again to count them, with theories pre-enumerated only when the run's test cases are.
- `FrontrunOrderer` first applies xUnit's default order, then sorts by tier. A collection, class, or method sorts by its best test.
- A message sink starts each test's coverage scope when its test case starts, and records its result and coverage when it finishes. A test case's key is its display name, so each pre-enumerated theory row is its own test. A failed test makes the run fail, and any other error message, such as a fixture cleanup failure, makes it incomplete.
- Probes that run with no current scope look up `TestContext.Current`, so a test's constructor and `Dispose` count toward it.

## NUnit

`Frontrun.NUnit` supports NUnit 4 and 5. It builds against NUnit 4.0, and its tests run NUnit 5. Its targets add the assembly attribute `Frontrun`, which is both an `IApplyToTest` and an assembly-level `ITestAction`.

- NUnit applies the attribute to the loaded test tree before it runs. Frontrun loads the plan for the tree's tests and removes the tests that `FRONTRUN_ONLY` skips, and the suites left empty, from the tree.
- It orders each suite's children by setting NUnit's `Order` property, which NUnit runs before children without one. A suite sorts by its best test. A suite whose children use `[Order]` keeps their order.
- NUnit reports no source files, so Frontrun reads them from the test assembly's portable PDB, next to it or embedded. PDB paths mapped by `SourceRoot` are not mapped back, so such tests have no file and are ranked by coverage and history only.
- The test action starts each test's coverage scope before it runs and records its result and coverage after. A test's key is its full name, so each test case of a parameterized test is its own test. Ignored and explicit tests that do not run have no result.
- Probes that run with no current scope look up NUnit's current test. Code that runs in a fixture's one-time setup or constructor counts toward every test in that fixture.
- The runner's filter is not known when the tree loads, so a run is full when every runnable test in the tree ran. NUnit also loads the tree to list tests without running them, which prints the `FRONTRUN_ONLY` summary.

## Supported Framework Versions

Frontrun supports xUnit v3 `>=4.0.4 <5`, NUnit `>=4.0.1 <6`, and MSTest `>=3.9.3 <5`. The integration code is the same for every version except where a framework changed an interface Frontrun uses. Those differences live in one place per framework, and each is listed at the top of the files named here.

| Framework | Version | Difference | Where |
| --- | --- | --- | --- |
| xUnit v3 | 4.0.4 and later | None. | `Frontrun.Xunit` |
| NUnit | 4.0.1 and later | None. | `Frontrun.NUnit` |
| MSTest | 3.9.3 to 3.x | Assembly `Microsoft.VisualStudio.TestPlatform.TestFramework`. No global test hooks or test filters, so the generated file replaces the `TestMethod` attribute and skips tests with an inconclusive result. | `build/mstest3/Hooks.g.cs`, `Frontrun.MSTest.V3/Hooks.cs` |
| MSTest | 3.10 and later | Captures the console's error writer while a test runs, so Frontrun writes to the process's own standard error. | `Frontrun.MSTest.V3/Hooks.cs` |
| MSTest | 4.3 and later | Assembly `MSTest.TestFramework`. Global test hooks and test filters, so tests are skipped before their class loads. | `build/mstest4/Hooks.g.cs`, `Frontrun.MSTest/V4/Hooks.cs` |

CI runs the tests on the oldest and the latest supported version of each framework that has more than one, through the `nunit`, `mstest`, and `mstest3` entries of the matrix in `test.yml`. Add an entry when a new version needs its own code or tests.

## MSTest

`Frontrun.MSTest` supports MSTest 3.9.3 and newer. MSTest 3 and MSTest 4 differ in the hooks that wrap a test, and in the name of their assembly, so one assembly cannot bind to both. The package therefore ships a build for each, and its targets add one generated file to the test project, chosen by which assembly the project references. The file is added to the test project, rather than as an assembly attribute, because MSTest finds global hooks only in test classes of the test assembly. The package does not depend on MSTest, so that a project resolves its own version.

| Folder | Holds |
| --- | --- |
| `src/Frontrun.MSTest.Shared` | `MSTestRun`, the code for every version. It is compiled into both builds and keeps what differs out of itself. |
| `src/Frontrun.MSTest` | The package, and the MSTest 4 build, `Frontrun.MSTest.dll`, which holds the hooks in `V4/` and builds against MSTest 4.3. Its tests run the latest MSTest. |
| `src/Frontrun.MSTest.V3` | The MSTest 3 build, `Frontrun.MSTest.V3.dll`, which holds the hooks and builds against MSTest 3.9.3. It ships in the same package. |
| `src/Frontrun.MSTest/build` | The targets, and the generated file for each version in `mstest3/` and `mstest4/`. Keep these thin. |

These apply to every version:

- MSTest has no public way to order tests, so Frontrun keeps MSTest's order and only picks tests. `FRONTRUN_ONLY` still runs only the likely or affected tests.
- MSTest asks about tests one at a time, so the first question loads the plan for every test method that the test assembly declares, found by reflection. Files come from the portable PDB, as for NUnit.
- A test's key is its class's full name and its method's name, so data rows and overloads count as one test.
- A class's `[ClassInitialize]` runs before its first test starts, so its lines run outside tests, and a change to them runs every test.
- MSTest has no hook after the last test that a package can add without clashing with the project's own `[AssemblyCleanup]`, so the run ends when the last test that Frontrun picks finishes, once every test ran each of its `[DataRow]` rows. A test that takes rows from another source makes the run end 250 milliseconds after its last test finishes, unless another test or data row starts. The run also ends when the test host process exits, whichever comes first. VSTest can stop the test host while its exit handlers run, so the exit alone is not reliable. A run is full when every test method without `[Ignore]` or another condition attribute started.

### MSTest 4

- The generated file registers a test filter with `TestFilterProvider`, which MSTest marks experimental, so the file suppresses `MSTESTEXP`. MSTest asks the filter about each test before its class loads, and the filter skips the tests that `FRONTRUN_ONLY` does not pick, which MSTest reports as skipped. A project that registers its own test filter gets a duplicate attribute error, CS0579, and must set `Frontrun` to `false`.
- The file's `[GlobalTestInitialize]` and `[GlobalTestCleanup]` hooks start each test's coverage scope and record its result and coverage. They run around the test class's constructor, so it counts toward the test.

### MSTest 3

- MSTest 3 has no global test hooks and no test filters, and its only wrapper around each test is `TestMethodAttribute.Execute`, which the generated file overrides in `FrontrunTestMethodAttribute` and `FrontrunDataTestMethodAttribute`. Global using aliases make the test project's `[TestMethod]` and `[DataTestMethod]` mean these attributes, so tests need no change.
- A test that `FRONTRUN_ONLY` does not pick returns an inconclusive result, which VSTest and Microsoft.Testing.Platform report as skipped, and has no recorded result.
- The wrapper runs once per data row, around the test's own initialize and cleanup methods.
- MSTest 3.10 and later capture the console's error writer while a test runs, and Frontrun first writes inside a test, so the hooks write to the process's own standard error.

## Data

Each test project runs in its own process, so each keeps its own data in `<TestProject>/obj/frontrun/`, which the standard .NET `.gitignore` already ignores. CI caches `**/obj/frontrun` between builds.

- `baseline.json` holds the commit the coverage was recorded at, when, the .NET version, the framework, and the data format version.
- `coverage.json.gz` maps each test to the lines it ran in each file.
- `history.json` holds each test's results in its last runs and its duration.

A map from another .NET major version or data format is not used.

## Recording

.NET has no per-test line coverage, so Frontrun instruments code itself with [Mono.Cecil](https://github.com/jbevain/cecil).

- After the test project copies its files to the output folder, the MSBuild task rewrites the copies of assemblies from project references. It skips the test assembly itself, NuGet packages, assemblies without a portable PDB, and assemblies it already instrumented. It warns with `FRONTRUN1` instead of failing the build when an assembly cannot be rewritten.
- Each sequence point in the PDB gets a probe that calls `Frontrun.Coverage.Hit` with the module and point numbers. Branches and exception handlers that targeted the instruction now target its probe, and the sequence point moves to the probe, so debugging and stack traces still work. An injected `<Frontrun>Module` class registers the module's files and line ranges in its static constructor.
- PDB paths mapped by `SourceRoot`, as under `ContinuousIntegrationBuild`, are mapped back to local paths.
- The task writes the new assembly and PDB to a temporary folder and moves them over the copies, so that a copy hard-linked to the project's own output stays untouched.
- Each test sets an `AsyncLocal` current test, so hits follow `await` and `Task.Run`. A hit on a thread with no current test, such as a timer, belongs to every test running at that moment. A hit while no test runs, such as in a static constructor before the first test, is recorded as running outside tests. A test may get more lines than it ran but never fewer, so that a change never skips a test that runs it.
- Parallelism stays as the project configures it.
- Only a full run on a clean working tree saves coverage, and only when every test passed and `HEAD` did not move. A filtered run, a failing run, or a run with `FRONTRUN_ONLY` saves results only.

## Changes

Frontrun diffs the baseline commit against the working tree with `git diff -U0`, including uncommitted and untracked files, and fetches the baseline commit when a shallow clone lacks it. The rules are conservative, so that `FRONTRUN_ONLY` never skips a test that could fail:

- Hunks of only blank lines and C# comments are ignored.
- A pure insertion maps to the lines on both sides of it.
- A changed line that no test ran, a changed line that ran outside tests, a new source file, a file that is not C#, and a `fullRun` path mean every test is likely. The default `fullRun` paths are MSBuild and NuGet files such as `*.csproj`, `Directory.Build.props`, `Directory.Packages.props`, `global.json`, and `packages.lock.json`, and test configuration such as `*.runsettings` and `xunit.runner.json`.
- Renames count as a deleted file and a new file.

Lines that are not executable, such as signatures, attributes, and fields, have no sequence point, so changing them alone means a full run. Constants are inlined into their callers, so coverage cannot tell who uses one.

## Order

Every test falls in one tier:

1. Covers a changed line and failed recently.
2. Lives in a new or changed test file.
3. Covers a changed line.
4. Failed recently.
5. Everything else.

Within a tier, shorter tests run first, and a CRC-32 of the run's seed and the test's key breaks ties. Frameworks run classes and collections as units, so Frontrun orders each unit by its best test, and tests within it by their own tier. `FRONTRUN_ONLY=likely` runs tiers 1 to 4, and `FRONTRUN_ONLY=affected` runs tiers 1 to 3.

## Libraries

Mono.Cecil is used by the MSBuild task only and is not a runtime dependency of test projects. The task compiles against MSBuild 18.0, which the .NET 10 SDK ships, so every supported SDK loads it. The runtime uses the .NET base class library for JSON, compression, and processes. It computes CRC-32 itself, because the base class library has none outside the System.IO.Hashing package.

## Benchmarks

The benchmarks use BenchmarkDotNet, the standard .NET benchmark library, rather than hand-written timers. They run in process with its in-process toolchain, so each size generates and builds its repository once rather than once per benchmark. The generated repositories are seeded, so every run times the same code, tests, and change. Whole runs start the built test executable, as `dotnet test` does, so they include the cost the user sees: instrumented code, the coverage files, and the plan.

## Performance

Most of a run's own cost is starting Git processes, since each one takes several milliseconds. A run starts as few as it can, and overlaps the rest with other work.

- One `git status --porcelain=v2 --branch` call reads both whether the working tree is clean and the commit it is on, rather than one call for each.
- The plan diffs against the baseline commit first, and looks for that commit, fetching it if needed, only when the diff fails. Most runs have the commit, so they skip that call.
- The plan lists untracked files on another thread while Git diffs.
- The xUnit adapter counts the assembly's tests on another thread while the plan loads, and cancels the count when the plan selects only some tests.

These changes saved about 10% of an ordered run at 1,000 tests. Caching the real path of each folder was rejected, because it made no measurable difference.

## Logo

The logo in `assets/logo.svg` is a hand-written SVG adapted from the [frontrun-rb](https://github.com/dblock/frontrun-rb) logo, which uses the same MIT license: two chevrons, like a fast-forward button. The red chevron comes first, for the failing tests that run first, and the green one follows, for the tests that pass. The red `#cd0000` and green `#00cd00` are the xterm terminal colors of the Ruby logo. The square is a dark .NET purple, `#1e0f4d`, instead of dark green, so both chevrons keep their contrast. Two chevrons with a gap stay legible down to 16 pixels. Edit the SVG directly; no render step is needed. The README links it from the `master` branch by absolute URL, so it also shows on NuGet, and the packages do not include it.
