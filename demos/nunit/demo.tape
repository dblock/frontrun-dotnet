# Records demo.gif and demo.mp4. Pack Frontrun as the README says, then run `vhs demo.tape` in this folder, on a clean checkout.
Output "demo.gif"
Output "demo.mp4"

Set Shell "bash"
Set FontSize 20
Set Width 1440
Set Height 900
Set Margin 30
Set MarginFill "#1e1e2e"
Set Padding 20
Set TypingSpeed 15ms
Set Theme "Catppuccin Mocha"

Hide
Type "export PS1='$ ' DOTNET_NOLOGO=1 && dotnet build -v q >/dev/null && rm -rf obj/frontrun && clear"
Enter
Wait@120s /\$\s*$/
Show

Type "# A full passing run records which lines each test runs."
Enter
Type "dotnet test --settings .runsettings --output detailed 2>&1 | grep -E '^(frontrun:|passed|failed) |(total|failed|succeeded): '"
Enter
Wait@60s /\$\s*$/
Sleep 2s

Hide
Type "clear"
Enter
Sleep 500ms
Show

Type "# Break the discount: 20% instead of 10%."
Enter
Type "sed -i '' 's|subtotal / 10|subtotal / 5|' ../Shop/Discount.cs"
Enter
Type "git diff --color -U0 .. | tail -2"
Enter
Wait /\$\s*$/
Type "# Run only the likely tests."
Enter
Type "FRONTRUN_ONLY=likely dotnet test --settings .runsettings --output detailed 2>&1 | grep -E '^(frontrun:|passed|failed) |(total|failed|succeeded): '"
Enter
Wait@60s /\$\s*$/
Type "# Only the 4 tests that cover the changed line ran, and they failed."
Enter
Sleep 2s

Hide
Type "clear"
Enter
Sleep 500ms
Show

Type "# Run all the tests."
Enter
Type "dotnet test --settings .runsettings --output detailed 2>&1 | grep -E '^(frontrun:|passed|failed) |(total|failed|succeeded): '"
Enter
Wait@60s /\$\s*$/
Type "# Frontrun ran the failing tests first, and they failed again."
Enter
Sleep 2s

Hide
Type "clear"
Enter
Sleep 500ms
Show

Type "# Undo it, and run all the tests."
Enter
Type "git checkout -- ../Shop/Discount.cs"
Enter
Type "dotnet test --settings .runsettings --output detailed 2>&1 | grep -E '^(frontrun:|passed|failed) |(total|failed|succeeded): '"
Enter
Wait@60s /\$\s*$/
Type "# Fixed: all the tests pass. The tests that just failed ran first."
Enter
Sleep 3s

Hide
Type "git checkout -- ../Shop/Discount.cs"
Enter
Sleep 1s
