using System.Collections.Concurrent;
using System.Reflection;

namespace Frontrun.Core;

/// <summary>Connects a test framework to Frontrun: loads the plan, picks and orders tests, and records the run.</summary>
internal sealed class Session
{
    private readonly Git _git;
    private readonly Run _run;
    private readonly string _name;
    private readonly ConcurrentDictionary<string, string?> _relative = new(StringComparer.Ordinal);

    private Session(Settings settings, string framework, string name, Func<bool>? instrumented)
    {
        Settings = settings;
        _git = new Git(settings.Root);
        _run = new Run(settings, framework, _git, instrumented);
        _name = name;
    }

    public Settings Settings { get; }

    /// <summary>Gets the plan when there is data to order by, else null.</summary>
    public Plan? Plan { get; private set; }

    /// <summary>Gets the tests that <c>FRONTRUN_ONLY</c> picks, or null to run every test.</summary>
    public Selection? Selection { get; private set; }

    /// <summary>The assembly metadata that holds the test project's folder, which the build targets add.</summary>
    public const string ProjectDirectory = "Frontrun.ProjectDirectory";

    /// <summary>Opens a session for the test project that the build targets recorded in a test assembly, or returns null.</summary>
    /// <param name="assembly">The test assembly.</param>
    /// <param name="framework">The framework recorded with the coverage, such as <c>xunit</c>.</param>
    /// <param name="name">The framework's name in messages, such as <c>xUnit</c>.</param>
    /// <param name="env">The environment, or null for this process's.</param>
    /// <param name="instrumented">Gets whether instrumented code ran, or null for <see cref="Recorder.Instrumented"/>.</param>
    public static Session? Open(Assembly assembly, string framework, string name, IReadOnlyDictionary<string, string>? env = null, Func<bool>? instrumented = null)
    {
        var root = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(attribute => attribute.Key == ProjectDirectory)?.Value;
        if (string.IsNullOrEmpty(root))
        {
            Log.WarnOnce($"{assembly.GetName().Name} has no {ProjectDirectory} metadata, so its folder is unknown. Keeping {name}'s order.");
            return null;
        }

        return Open(root, framework, name, env, instrumented);
    }

    /// <summary>Opens a session for a test project, or returns null when Frontrun is off or its settings are invalid.</summary>
    /// <param name="root">The test project's folder, which holds <c>frontrun.json</c>.</param>
    /// <param name="framework">The framework recorded with the coverage, such as <c>xunit</c>.</param>
    /// <param name="name">The framework's name in messages, such as <c>xUnit</c>.</param>
    /// <param name="env">The environment, or null for this process's.</param>
    /// <param name="instrumented">Gets whether instrumented code ran, or null for <see cref="Recorder.Instrumented"/>.</param>
    public static Session? Open(string root, string framework, string name, IReadOnlyDictionary<string, string>? env = null, Func<bool>? instrumented = null)
    {
        try
        {
            var settings = Settings.Load(root, env ?? Settings.Environment());
            return settings.Enabled ? new Session(settings, framework, name, instrumented) : null;
        }
        catch (FrontrunException e)
        {
            Log.WarnOnce($"{e.Message} Keeping {name}'s order.");
            return null;
        }
    }

    /// <summary>Gets a path relative to the repository root with <c>/</c> separators, or null outside it.</summary>
    public string? Relative(string? path) => path is null ? null : _relative.GetOrAdd(path, _git.Relative);

    /// <summary>Loads the plan for the tests about to run, and with <c>FRONTRUN_ONLY</c> prints which of them run.</summary>
    /// <param name="tests">Every test about to run, with its file relative to the repository root.</param>
    /// <param name="seed">The run's seed, which breaks ties.</param>
    public void Load(IReadOnlyCollection<(string Key, string? File)> tests, int seed)
    {
        try
        {
            var plan = Core.Plan.Load(Settings, _git, tests.Select(test => test.File).OfType<string>().ToHashSet(StringComparer.Ordinal), seed);
            if (Settings.Only is { } only)
            {
                Selection = new Selection(plan, only);
                Log.WarnOnce(Selection.Summary(tests));
            }

            Plan = plan.HasData ? plan : null;
        }
        catch (FrontrunException e)
        {
            Log.WarnOnce($"{e.Message} Keeping {_name}'s order.");
        }
    }

    /// <summary>Gets whether <c>FRONTRUN_ONLY</c>, if set, picks a test.</summary>
    public bool Includes(string key, string? file) => Selection?.Includes(key, file) ?? true;

    /// <summary>Starts the run, and records coverage when every test runs on a clean commit.</summary>
    public void Start(bool full) => _run.Start(full);

    /// <summary>Records the lines a test ran and stops attributing hits to it.</summary>
    public void Covered(string key, string? file, Recorder.Scope scope) => _run.Covered(key, file, Recorder.End(scope, Relative));

    /// <summary>Records the lines that ran for several tests, such as in their fixture's setup, and stops attributing hits to them.</summary>
    public void Covered(IEnumerable<(string Key, string? File)> tests, Recorder.Scope scope)
    {
        var lines = Recorder.End(scope, Relative);
        foreach (var (key, file) in tests)
        {
            _run.Covered(key, file, lines);
        }
    }

    public void Result(string key, string? file, bool passed, double duration) => _run.Result(key, file, passed, duration);

    /// <summary>Records the lines that ran outside tests, and writes the data.</summary>
    /// <param name="complete">Whether every test ran, with no errors outside tests.</param>
    /// <param name="passed">Whether every test passed.</param>
    public void Finish(bool complete, bool passed)
    {
        if (_run.Recording)
        {
            _run.Covered(Recorder.Ambient, null, Recorder.TakeAmbient(Relative));
        }

        _run.Finish(complete, passed);
    }
}
