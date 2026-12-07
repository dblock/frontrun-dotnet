namespace Frontrun.Core;

/// <summary>Puts each test in a tier, and orders tests and groups of tests.</summary>
internal sealed class Ranker(IReadOnlyDictionary<string, HistoryEntry> history, Changes changes, int failedRuns, int seed = 0)
{
    private static readonly string[] Reasons =
    [
        "covers a changed line and failed recently",
        "is in a new or changed test file",
        "covers a changed line",
        "failed recently",
        "no reason to run early",
    ];

    public int Seed { get; } = seed;

    /// <summary>Gets a test's tier, from 1 for the most likely to fail to 5.</summary>
    public int Tier(string? key, string? file)
    {
        var affected = key is not null && changes.Affected.Contains(key);
        var failed = Failed(key);
        if (affected && failed)
        {
            return 1;
        }

        if (file is not null && changes.TestFiles.Contains(file))
        {
            return 2;
        }

        if (affected)
        {
            return 3;
        }

        return failed ? 4 : 5;
    }

    public static string Reason(int tier) => Reasons[tier - 1];

    public bool Failed(string? key) =>
        key is not null && history.TryGetValue(key, out var entry) && entry.Passed is { } passed && passed.TakeLast(failedRuns).Contains(false);

    public double Duration(string? key) =>
        key is not null && history.TryGetValue(key, out var entry) ? entry.Duration : 0;

    /// <summary>Orders a test by tier, then duration, then the seed.</summary>
    public (int Tier, double Duration, uint Tiebreak) SortKey(string key, string? file, string? id = null) =>
        (Tier(key, file), Duration(key), Tiebreak(id ?? key));

    /// <summary>Orders a group by its best tier, then its total duration, then the seed.</summary>
    public (int Tier, double Duration, uint Tiebreak) GroupKey(string id, IEnumerable<(string Key, string? File)> members, string? file = null)
    {
        var list = members.ToList();
        var best = list.Count == 0 ? Tier(null, file) : list.Min(member => Tier(member.Key, member.File));
        return (best, list.Sum(member => Duration(member.Key)), Tiebreak(id));
    }

    public uint Tiebreak(string id) => Crc32.Compute($"{Seed}:{id}");
}
