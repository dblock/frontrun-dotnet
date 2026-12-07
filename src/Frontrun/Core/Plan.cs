namespace Frontrun.Core;

/// <summary>The data, the changes, and the ranking for one run.</summary>
internal sealed class Plan(Settings settings, Store store, Changes changes, Ranker ranker)
{
    public Settings Settings { get; } = settings;

    public Store Store { get; } = store;

    public Changes Changes { get; } = changes;

    public Ranker Ranker { get; } = ranker;

    /// <summary>Gets why <c>FRONTRUN_ONLY</c> picks every test, or null.</summary>
    public string? FullReason => Changes.FullReason;

    /// <summary>Gets whether there is any data to order by.</summary>
    public bool HasData => Store.History.Count > 0 || Changes.Problem is null;

    public static Plan Load(Settings settings, Git git, IReadOnlySet<string> testFiles, int seed = 0)
    {
        var store = new Store(settings.DataPath);
        var changes = new Changes(settings, store, git, testFiles, Environment.Version.Major);
        return new Plan(settings, store, changes, new Ranker(store.History, changes, settings.FailedRuns, seed));
    }
}
