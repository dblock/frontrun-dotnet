# Working on Frontrun

Read [Contributing](CONTRIBUTING.md) for setup, commands, tests, and PR rules, and [Design](DESIGN.md) for the design. Frontrun orders and selects tests inside a project's own xUnit v3, NUnit, or MSTest run. It is not a test runner, a remote service, or a test sharding tool.

## Rules to Keep

- User documentation is the README, which holds only installation and first use, and one page per topic in `docs/`: installing with an agent, GitHub Actions, configuration, and limitations. Link new pages from the Documentation section of the README, and keep DESIGN to design and rationale.
- Libraries are in `src/`, tests in `test/`, and scripts in `scripts/`. The solution is `Frontrun.slnx`, versions live in `Directory.Build.props`, and package versions in `Directory.Packages.props`.
- Support test projects on .NET 10 and newer, on VSTest and Microsoft.Testing.Platform. Keep the MSBuild task on `netstandard2.0` so Visual Studio's MSBuild loads it.
- The runtime in `src/Frontrun` knows no test framework. Framework packages depend on it, never the other way around. Mono.Cecil stays a build-time dependency of the MSBuild task and never reaches test projects at runtime.
- Record only full runs of a clean working tree, and save coverage only when every test passed and `HEAD` did not move. Any filter or `FRONTRUN_ONLY` makes a run partial. A partial run still saves results.
- Coverage may include more lines than a test ran, never fewer, so that a change never skips a test that runs it. When a change cannot be connected to tests, `FRONTRUN_ONLY` runs every test.
- Keep the project's own parallelism. Do not force tests to run one at a time to attribute coverage.
- Instrument only copies in the test output folder, and replace them rather than write through them, since they may be hard links to the project's own output. Keep PDBs rewritten so that debugging and stack traces still work.
- Never fail the build when an assembly cannot be instrumented: warn with `FRONTRUN1` and leave it uninstrumented.
- Keep the MSBuild packages at the version the oldest supported SDK ships, 18.0 for .NET 10.
- Framework adapters go through `Session` in the runtime, which loads the plan, selects tests, and records the run. Keep framework-specific code in the adapter packages.
- Line numbers in `test/Fixtures/Sample/Shop.cs` are part of the instrumentation tests. Add new code at the end of the file.
- `Frontrun.NUnit` builds against the oldest supported NUnit, 4.0, in `Directory.Packages.props`. The tests run the latest NUnit through `VersionOverride`, and the package check runs the oldest. Use only NUnit APIs that both have.
- Each MSTest major version has its own code: `Frontrun.MSTest` builds against the oldest supported MSTest 4, 4.3, in the same way, and `Frontrun.MSTest.V3` builds against MSTest 3.9.3. Both compile the version-neutral `Frontrun.MSTest.Shared/MSTestRun.cs`, and the targets pick `build/mstest3/Hooks.g.cs` or `build/mstest4/Hooks.g.cs` by the referenced assembly. Keep the generated files thin and their logic in the libraries. List every difference between framework versions in the table in DESIGN and at the top of the file that handles it, and keep it out of the shared code.
- Never break the user's run: configuration and data errors warn once on standard error and keep the framework's order.
- Test behavior with real `dotnet test` runs in subprocesses, not mocks alone. Aim for close to full line and branch coverage, and report gaps with reasons.
- Keep the demos in `demos/` working, and record `demo.gif` and `demo.mp4` again with `vhs demo.tape` when a change alters their output, then shrink only the new recordings once with `dotnet run scripts/shrink-demos.cs`. Update the output in each demo's README to match, and check the demos with `dotnet run scripts/check-demos.cs artifacts/package` after packing.
- Benchmarks live in `bench/`. Keep them working, and report measured before-and-after numbers from them for performance changes.
- Validate with `dotnet test` and `npm run lint` before every push, and with the package commands in CONTRIBUTING when packaging changes.

## Safety

- Do not drop runtimes, operating systems, coverage, or package checks from CI to save time. Keep a CI change made for speed only when step times across several runs show that it helps.
- The Publish workflow pushes release commits and tags straight to `master`. Every other change goes through a PR. Keep `scripts/check-docs.cs` and its tests in sync with the changelog format.
- Do not merge, publish, create release tags, or change repository protections without authorization. See RELEASING.
- Never force-push `master`.
- Preserve unrelated changes, and never discard work to clean up.
