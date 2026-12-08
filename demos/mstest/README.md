# MSTest Demo

The [shop](../Shop) tested with MSTest. `Shop.Tests.csproj` references `Frontrun.MSTest` and runs on Microsoft.Testing.Platform. MSTest has no way to change the order of tests, so with MSTest Frontrun only picks the tests to run, with `FRONTRUN_ONLY`, and full runs keep MSTest's order.

![MSTest demo](demo.gif)

The recording breaks the discount, runs only the likely tests, then all the tests, and fixes it. It is also an [MP4 video](demo.mp4).

## Setup

Pack Frontrun as the [demos](../README.md) say, then run the demo from this folder, in a clean checkout. `--output detailed` prints each test as it finishes, and `grep` keeps the test results and the messages from Frontrun.

```sh
alias run="dotnet test --output detailed 2>&1 | grep -E '^(frontrun:|passed|failed|skipped) |(total|failed|succeeded|skipped): '"
```

## 1. Record a Baseline

A full passing run of a clean working tree records which lines each test runs, in `obj/frontrun`.

```console
$ run
passed AddsItems (13ms)
passed AddsUpPrices (0ms)
passed DiscountsLargeOrders (0ms)
passed TakesNothingOffSmallOrders (0ms)
passed TakesTenPercentOffOrdersOf100 (0ms)
passed TakesTenPercentOffLargerOrders (0ms)
passed ListsItems (0ms)
passed TotalsWithDiscountAndTax (0ms)
passed ChargesTheRate (0ms)
passed RoundsToTheCent (0ms)
  total: 10
  failed: 0
  succeeded: 10
  skipped: 0
```

## 2. Break a Line

Make the discount 20% instead of 10%.

```sh
sed -i '' 's|subtotal / 10|subtotal / 5|' ../Shop/Discount.cs
```

On Linux, use `sed -i` without `''`.

Run only the likely tests. The 4 tests that cover the changed line run, and fail. MSTest reports the other tests as skipped.

```console
$ FRONTRUN_ONLY=likely run
frontrun: running 4 of 10 tests: 4 cover changed lines.
skipped AddsItems
skipped AddsUpPrices
failed DiscountsLargeOrders (15ms)
skipped TakesNothingOffSmallOrders
failed TakesTenPercentOffOrdersOf100 (0ms)
failed TakesTenPercentOffLargerOrders (0ms)
skipped ListsItems
failed TotalsWithDiscountAndTax (1ms)
skipped ChargesTheRate
skipped RoundsToTheCent
  total: 10
  failed: 4
  succeeded: 0
  skipped: 6
```

Run all the tests. They run in MSTest's order. The working tree has changes, so this run records results but no coverage.

```console
$ run
frontrun: the working tree has changes, so no coverage is recorded.
passed AddsItems (12ms)
passed AddsUpPrices (0ms)
failed DiscountsLargeOrders (3ms)
passed TakesNothingOffSmallOrders (0ms)
failed TakesTenPercentOffOrdersOf100 (0ms)
failed TakesTenPercentOffLargerOrders (0ms)
passed ListsItems (0ms)
failed TotalsWithDiscountAndTax (0ms)
passed ChargesTheRate (0ms)
passed RoundsToTheCent (0ms)
  total: 10
  failed: 4
  succeeded: 6
  skipped: 0
```

## 3. Fix It

Undo the change and run all the tests. This run is full, passing, and clean, so it records a new baseline.

```console
$ git checkout -- ../Shop/Discount.cs
$ run
passed AddsItems (13ms)
passed AddsUpPrices (0ms)
passed DiscountsLargeOrders (0ms)
passed TakesNothingOffSmallOrders (0ms)
passed TakesTenPercentOffOrdersOf100 (0ms)
passed TakesTenPercentOffLargerOrders (0ms)
passed ListsItems (0ms)
passed TotalsWithDiscountAndTax (0ms)
passed ChargesTheRate (0ms)
passed RoundsToTheCent (0ms)
  total: 10
  failed: 0
  succeeded: 10
  skipped: 0
```

## 4. Change a Test

Rename a test. The tests in a changed test file run, even when they cover no changed line.

```sh
sed -i '' 's/ChargesTheRate/ChargesEightPercent/' TaxTests.cs
```

```console
$ FRONTRUN_ONLY=likely run
frontrun: running 2 of 10 tests: 2 are in changed test files.
skipped AddsItems
skipped AddsUpPrices
skipped DiscountsLargeOrders
skipped TakesNothingOffSmallOrders
skipped TakesTenPercentOffOrdersOf100
skipped TakesTenPercentOffLargerOrders
skipped ListsItems
skipped TotalsWithDiscountAndTax
passed ChargesEightPercent (12ms)
passed RoundsToTheCent (0ms)
  total: 10
  failed: 0
  succeeded: 2
  skipped: 8
```

## Reset

```sh
git checkout -- .
rm -rf obj/frontrun
```
