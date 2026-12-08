# GitHub Actions

Frontrun keeps its data in `obj/frontrun` in each test project. Restore it before the tests and save it even when they fail. This workflow runs the likely tests first, and when they pass, runs every test, which records coverage for the next build.

```yaml
steps:
  - uses: actions/checkout@v7
  - uses: actions/setup-dotnet@v6
    with:
      dotnet-version: 10.0.x
  - uses: actions/cache/restore@v6
    with:
      path: '**/obj/frontrun'
      key: frontrun-${{ github.run_id }}-${{ github.run_attempt }}
      restore-keys: frontrun-
  - run: dotnet test
    env:
      FRONTRUN_ONLY: likely
  - run: dotnet test
  - uses: actions/cache/save@v6
    if: always()
    with:
      path: '**/obj/frontrun'
      key: frontrun-${{ github.run_id }}-${{ github.run_attempt }}
```

The baseline commit must be reachable. Frontrun fetches it when a shallow clone lacks it, so the default `actions/checkout` depth works.
