# Installing Frontrun With an Agent

Follow these steps in the project that should use Frontrun.

1. Check the requirements: the .NET 10 SDK or newer, Git, and a C# test project that targets .NET 10 or newer and passes `dotnet test`. The test project uses xUnit v3 `>= 4.0.4, < 5`, NUnit `>= 4.0.1, < 6`, or MSTest `>= 3.9.3, < 5`. Stop and tell the user if one is missing.
2. Add the package for the test framework to the test project, from the folder that holds its `.csproj` file: `dotnet add package Frontrun.Xunit` for xUnit v3, `dotnet add package Frontrun.NUnit` for NUnit, or `dotnet add package Frontrun.MSTest` for MSTest. It adds the latest release, and works with central package management. Do not change other packages or the SDK version. Do not add a package for each MSTest major version, since `Frontrun.MSTest` supports MSTest 3 and 4.
3. Make sure Git ignores the data folder, `obj/frontrun` in the test project. The standard .NET `.gitignore` ignores `obj/` already. Check with `git check-ignore -v <test project>/obj/frontrun/baseline.json`, and add `obj/` to `.gitignore` if it is not ignored.
4. Commit the change, then run the full test suite once with `FRONTRUN_ONLY` unset, as `dotnet test`. A full passing run prints nothing from Frontrun. It recorded a baseline when `obj/frontrun` in the test project holds `baseline.json`, `coverage.json.gz`, and `history.json`. If the tests fail, or a file is missing, tell the user what the run printed, and stop.
5. Add the section below to `AGENTS.md`, or to `CLAUDE.md` if that is the file the project uses, and commit it.
6. Tell the user what you added, and which command runs only the likely tests.

## Section to Add

```markdown
## Testing With Frontrun

This project uses Frontrun, which runs the tests most likely to fail first.

- While you work, run only the tests your change can affect: `FRONTRUN_ONLY=likely dotnet test`. Frontrun prints `frontrun: running 4 of 10 tests: 4 cover changed lines.` When it cannot connect a change to tests, it runs every test and says why. `FRONTRUN_ONLY=affected` skips the tests that only failed recently.
- A selected run is fast feedback, not proof. Commit your change, then run the full suite with `dotnet test` and `FRONTRUN_ONLY` unset before you push.
- Frontrun records what each test runs only during a full passing run on a clean working tree, so the commit and the full run also keep the next selected run accurate.
- Do not delete `obj/frontrun` in the test project, and do not set `FRONTRUN=0` or the MSBuild property `Frontrun` to `false`.
- Runs that filter tests, such as `dotnet test --filter ...`, and runs with `FRONTRUN_ONLY` never replace the recorded coverage. They save only which tests failed.
```

## Notes for the Agent

- With MSTest, Frontrun picks tests but keeps MSTest's order, so a full run does not put failing tests first. `FRONTRUN_ONLY=likely` still runs only the likely tests.
- A project that sets its own xUnit test framework or orderers, or its own MSTest test filter, gets error CS0579 and must set the MSBuild property `Frontrun` to `false`, as [Limitations](limitations.md) says.
