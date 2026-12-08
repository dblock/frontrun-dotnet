# xUnit v3 Demo

The [shop](../Shop) tested with xUnit v3. `Shop.Tests.csproj` references `Frontrun.Xunit`, and `xunit.runner.json` runs one test class at a time so that the order is easy to follow. The demo shows Frontrun running the tests most likely to fail first.

![xUnit v3 demo](demo.gif)

The recording breaks the discount, runs only the likely tests, then all the tests, and fixes it. It is also an [MP4 video](demo.mp4).

## Setup

Pack Frontrun as the [demos](../README.md) say, then run the demo from this folder, in a clean checkout. `--output detailed` prints each test as it finishes, and `grep` keeps the test results and the messages from Frontrun.

```sh
alias run="dotnet test --output detailed 2>&1 | grep -E '^(frontrun:|passed|failed) |(total|failed|succeeded): '"
```

## 1. Record a Baseline

A full passing run of a clean working tree records which lines each test runs, in `obj/frontrun`.

```console
$ run
passed Shop.Tests.ReceiptTests.TotalsWithDiscountAndTax (9ms)
passed Shop.Tests.ReceiptTests.ListsItems (5ms)
passed Shop.Tests.CartTests.AddsUpPrices (1ms)
passed Shop.Tests.CartTests.AddsItems (0ms)
passed Shop.Tests.CartTests.DiscountsLargeOrders (0ms)
passed Shop.Tests.TaxTests.RoundsToTheCent (0ms)
passed Shop.Tests.TaxTests.ChargesTheRate (0ms)
passed Shop.Tests.DiscountTests.TakesNothingOffSmallOrders (0ms)
passed Shop.Tests.DiscountTests.TakesTenPercentOffLargerOrders (0ms)
passed Shop.Tests.DiscountTests.TakesTenPercentOffOrdersOf100 (0ms)
  total: 10
  failed: 0
  succeeded: 10
```

## 2. Break a Line

Make the discount 20% instead of 10%.

```sh
sed -i '' 's|subtotal / 10|subtotal / 5|' ../Shop/Discount.cs
```

On Linux, use `sed -i` without `''`.

Run only the likely tests. The 4 tests that cover the changed line run, and fail.

```console
$ FRONTRUN_ONLY=likely run
frontrun: running 4 of 10 tests: 4 cover changed lines.
failed Shop.Tests.CartTests.DiscountsLargeOrders (10ms)
failed Shop.Tests.DiscountTests.TakesTenPercentOffLargerOrders (0ms)
failed Shop.Tests.DiscountTests.TakesTenPercentOffOrdersOf100 (0ms)
failed Shop.Tests.ReceiptTests.TotalsWithDiscountAndTax (2ms)
  total: 4
  failed: 4
  succeeded: 0
```

Run all the tests. xUnit runs a class's tests together, so Frontrun runs first the classes with tests that cover the change, and those tests first within each class. The working tree has changes, so this run records results but no coverage.

```console
$ run
frontrun: the working tree has changes, so no coverage is recorded.
failed Shop.Tests.DiscountTests.TakesTenPercentOffLargerOrders (10ms)
failed Shop.Tests.DiscountTests.TakesTenPercentOffOrdersOf100 (0ms)
passed Shop.Tests.DiscountTests.TakesNothingOffSmallOrders (0ms)
failed Shop.Tests.ReceiptTests.TotalsWithDiscountAndTax (2ms)
passed Shop.Tests.ReceiptTests.ListsItems (4ms)
failed Shop.Tests.CartTests.DiscountsLargeOrders (0ms)
passed Shop.Tests.CartTests.AddsItems (0ms)
passed Shop.Tests.CartTests.AddsUpPrices (0ms)
passed Shop.Tests.TaxTests.RoundsToTheCent (0ms)
passed Shop.Tests.TaxTests.ChargesTheRate (0ms)
  total: 10
  failed: 4
  succeeded: 6
```

## 3. Fix It

Undo the change and run all the tests. The tests that just failed still run first, and pass. This run is full, passing, and clean, so it records a new baseline.

```console
$ git checkout -- ../Shop/Discount.cs
$ run
passed Shop.Tests.CartTests.DiscountsLargeOrders (10ms)
passed Shop.Tests.CartTests.AddsUpPrices (0ms)
passed Shop.Tests.CartTests.AddsItems (4ms)
passed Shop.Tests.ReceiptTests.TotalsWithDiscountAndTax (0ms)
passed Shop.Tests.ReceiptTests.ListsItems (0ms)
passed Shop.Tests.DiscountTests.TakesTenPercentOffOrdersOf100 (0ms)
passed Shop.Tests.DiscountTests.TakesTenPercentOffLargerOrders (0ms)
passed Shop.Tests.DiscountTests.TakesNothingOffSmallOrders (0ms)
passed Shop.Tests.TaxTests.RoundsToTheCent (0ms)
passed Shop.Tests.TaxTests.ChargesTheRate (0ms)
  total: 10
  failed: 0
  succeeded: 10
```

## 4. Change a Test

Rename a test. The tests in a changed test file run early, even when they cover no changed line.

```sh
sed -i '' 's/ChargesTheRate/ChargesEightPercent/' TaxTests.cs
```

```console
$ FRONTRUN_ONLY=likely run
frontrun: running 2 of 10 tests: 2 are in changed test files.
passed Shop.Tests.TaxTests.RoundsToTheCent (9ms)
passed Shop.Tests.TaxTests.ChargesEightPercent (0ms)
  total: 2
  failed: 0
  succeeded: 2
```

## Reset

```sh
git checkout -- .
rm -rf obj/frontrun
```
