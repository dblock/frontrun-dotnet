# Configuration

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
