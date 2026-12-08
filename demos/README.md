# Demos

Each demo tests the same small shop library in `Shop/`, with items, a cart, a discount, tax, and a receipt, with one test framework. It shows Frontrun running the tests most likely to fail first.

- [xUnit v3](xunit/README.md)
- [NUnit](nunit/README.md)
- [MSTest](mstest/README.md), which only picks tests

Each demo installs Frontrun from this checkout. `nuget.config` adds `../artifacts/package` as a package source, and restores packages into `.packages/` rather than the global cache, so that a new pack of the same version is used. `Directory.Build.props` and `Directory.Packages.props` keep the repository's own build settings out of the demos. Frontrun records coverage only from a clean working tree, so run the steps in a clean checkout.

Pack Frontrun from the repository root before running a demo, and again after changing it.

```sh
dotnet pack -c Release -o artifacts/package
rm -rf demos/.packages/frontrun*
```

Each demo has a `demo.gif` and a `demo.mp4`, recorded with [VHS](https://github.com/charmbracelet/vhs) from its `demo.tape`. To record them again, pack Frontrun, commit any changes, then run `vhs demo.tape` in the demo's folder. Shrink the new recordings once with `dotnet run scripts/shrink-demos.cs` from the repository root, as [Contributing](../CONTRIBUTING.md#demos) says, and commit the result.
