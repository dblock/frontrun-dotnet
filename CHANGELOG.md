# Changelog

## 0.1.1 (Next)

- [#25](https://github.com/dblock/frontrun-dotnet/pull/25): Support MSTest 3.9.3 and newer - [@dblock](https://github.com/dblock).
- [#26](https://github.com/dblock/frontrun-dotnet/pull/26): Test the NUnit adapter on NUnit 4.0.1 and 4.6.1 in CI - [@dblock](https://github.com/dblock).
- [#28](https://github.com/dblock/frontrun-dotnet/pull/28): Test the MSTest adapter on MSTest 4.3.0 and 3.11.1 in CI, and keep its messages out of MSTest 3.10 and later test output - [@dblock](https://github.com/dblock).
- [#29](https://github.com/dblock/frontrun-dotnet/pull/29): Separate the code for each supported MSTest version and document the differences between framework versions - [@dblock](https://github.com/dblock).
- [#30](https://github.com/dblock/frontrun-dotnet/pull/30): Save an MSTest run when its last test finishes, not only when the test host exits - [@dblock](https://github.com/dblock).
- [#31](https://github.com/dblock/frontrun-dotnet/pull/31): Add instructions for installing Frontrun with a coding agent - [@dblock](https://github.com/dblock).
- [#33](https://github.com/dblock/frontrun-dotnet/pull/33): Pin GitHub Actions to commit SHAs, and have Dependabot update them, including nuget-package-release, in one pull request - [@dblock](https://github.com/dblock).
- Your contribution here.

## 0.1.0 (2026/12/08)

- [#2](https://github.com/dblock/frontrun-dotnet/pull/2): Add the framework-neutral runtime that reads settings, diffs changes, ranks tests, and stores results - [@dblock](https://github.com/dblock).
- [#4](https://github.com/dblock/frontrun-dotnet/pull/4): Instrument project assemblies in the test output folder to record the lines each test runs - [@dblock](https://github.com/dblock).
- [#5](https://github.com/dblock/frontrun-dotnet/pull/5): Add `Frontrun.Xunit`, which picks and orders xUnit v3 tests - [@dblock](https://github.com/dblock).
- [#6](https://github.com/dblock/frontrun-dotnet/pull/6): Add `Frontrun.NUnit`, which picks and orders NUnit tests - [@dblock](https://github.com/dblock).
- [#7](https://github.com/dblock/frontrun-dotnet/pull/7): Add `Frontrun.MSTest`, which picks MSTest tests - [@dblock](https://github.com/dblock).
- [#8](https://github.com/dblock/frontrun-dotnet/pull/8): Release to NuGet from a manually dispatched GitHub Actions workflow with trusted publishing - [@dblock](https://github.com/dblock).
- [#9](https://github.com/dblock/frontrun-dotnet/pull/9): Check documentation examples, package versions, and settings against the code - [@dblock](https://github.com/dblock).
- [#10](https://github.com/dblock/frontrun-dotnet/pull/10): Add a logo - [@dblock](https://github.com/dblock).
- [#11](https://github.com/dblock/frontrun-dotnet/pull/11): Add benchmarks for each phase and for whole runs - [@dblock](https://github.com/dblock).
- [#12](https://github.com/dblock/frontrun-dotnet/pull/12): Start fewer Git processes and overlap the rest, which makes an ordered run about 10% faster - [@dblock](https://github.com/dblock).
- [#14](https://github.com/dblock/frontrun-dotnet/pull/14): Document output, GitHub Actions caching, configuration, and limitations in the README - [@dblock](https://github.com/dblock).
- [#15](https://github.com/dblock/frontrun-dotnet/pull/15): Add an xUnit demo with a recording - [@dblock](https://github.com/dblock).
- [#16](https://github.com/dblock/frontrun-dotnet/pull/16): Add an NUnit demo with a recording - [@dblock](https://github.com/dblock).
- [#17](https://github.com/dblock/frontrun-dotnet/pull/17): Add an MSTest demo with a recording - [@dblock](https://github.com/dblock).
- [#18](https://github.com/dblock/frontrun-dotnet/pull/18): Shrink the demo recordings with `scripts/shrink-demos.cs` - [@dblock](https://github.com/dblock).
- [#19](https://github.com/dblock/frontrun-dotnet/pull/19): Check the demos against their READMEs in the Package workflow - [@dblock](https://github.com/dblock).
- [#20](https://github.com/dblock/frontrun-dotnet/pull/20): Release with `nuget-package-release` instead of a release script - [@dblock](https://github.com/dblock).
- [#21](https://github.com/dblock/frontrun-dotnet/pull/21): Walk through first use in the README and move GitHub Actions, configuration, and limitations into `docs/` - [@dblock](https://github.com/dblock).
