# Limitations

- MSTest has no way to change the order of tests, so with MSTest Frontrun keeps MSTest's order and only picks tests with `FRONTRUN_ONLY`.
- Coverage is recorded only by a full run of every test, on a clean working tree, when every test passed. A run with a filter, with `FRONTRUN_ONLY`, or with uncommitted changes saves results only.
- Frontrun instruments the assemblies of project references that have a portable PDB, and not NuGet packages. A change to a line that no test ran, such as a signature, a field, or code that runs outside tests, runs every test.
- A new source file, a change to a file that is not C#, and a rename run every test. Changes to only blank lines and comments in C# files are ignored.
- Constants are inlined into their callers, so a change to a constant runs every test.
- A project that sets its own xUnit test framework or orderers, or its own MSTest test filter, gets duplicate attribute error CS0579 and must set `Frontrun` to `false`.
- Each test project keeps its own data. Data from sharded or parallel CI jobs is not merged.
- Data recorded on another .NET major version is not used.
