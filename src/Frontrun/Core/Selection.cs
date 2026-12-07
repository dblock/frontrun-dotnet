namespace Frontrun.Core;

/// <summary>The tests that <c>FRONTRUN_ONLY</c> picks: likely is tiers 1 to 4, and affected is tiers 1 to 3.</summary>
internal sealed class Selection(Plan plan, string scope)
{
    private readonly int _limit = Settings.Scopes[scope];

    public string Scope { get; } = scope;

    /// <summary>Gets why every test runs, or null when the changes pick the tests.</summary>
    public string? AllReason => plan.FullReason;

    public bool Includes(string key, string? file) => AllReason is not null || plan.Ranker.Tier(key, file) <= _limit;

    /// <summary>Describes what runs, as in "running 3 of 10 tests: 2 cover changed lines, 1 failed recently."</summary>
    public string Summary(IReadOnlyCollection<(string Key, string? File)> tests)
    {
        if (AllReason is { } reason)
        {
            return $"running every test because {reason}.";
        }

        var tiers = tests.Select(test => plan.Ranker.Tier(test.Key, test.File)).Where(tier => tier <= _limit).ToList();
        if (tiers.Count == 0)
        {
            return "no tests cover the changes.";
        }

        var reasons = new List<string>();
        var lines = tiers.Count(tier => tier is 1 or 3);
        var files = tiers.Count(tier => tier == 2);
        var failed = tiers.Count(tier => tier == 4);
        if (lines > 0)
        {
            reasons.Add(lines == 1 ? "1 covers a changed line" : $"{lines} cover changed lines");
        }

        if (files > 0)
        {
            reasons.Add(files == 1 ? "1 is in a changed test file" : $"{files} are in changed test files");
        }

        if (failed > 0)
        {
            reasons.Add($"{failed} failed recently");
        }

        return $"running {tiers.Count} of {tests.Count} tests: {string.Join(", ", reasons)}.";
    }
}
