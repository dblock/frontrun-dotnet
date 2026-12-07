using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Frontrun.Core;

/// <summary>The commit a coverage map was recorded at.</summary>
internal sealed record Baseline(int Format, string Sha, DateTimeOffset Time, int Dotnet, string Framework, int Tests);

/// <summary>A test's file and the lines it ran, by file relative to the repository root.</summary>
internal sealed record TestCoverage(string? File, Dictionary<string, int[]> Lines);

/// <summary>A test's file, its recent results oldest first, and its last duration in seconds.</summary>
internal sealed record HistoryEntry(string? File, List<bool> Passed, double Duration);

/// <summary>A test's result in this run.</summary>
internal sealed record TestResult(string? File, bool Passed, double Duration);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Baseline))]
[JsonSerializable(typeof(Dictionary<string, TestCoverage>))]
[JsonSerializable(typeof(Dictionary<string, HistoryEntry>))]
internal sealed partial class StoreJson : JsonSerializerContext;

/// <summary>Reads and writes the data folder: the baseline, the coverage map, and the history.</summary>
internal sealed class Store(string path)
{
    public const int Format = 1;
    public const int HistorySize = 10;

    private Baseline? _baseline;
    private bool _baselineRead;
    private Dictionary<string, TestCoverage>? _coverage;
    private bool _coverageRead;
    private Dictionary<string, HistoryEntry>? _history;

    public string Path { get; } = path;

    /// <summary>Gets the baseline, or null.</summary>
    public Baseline? Baseline
    {
        get
        {
            if (!_baselineRead)
            {
                _baseline = Read("baseline.json", StoreJson.Default.Baseline);
                _baselineRead = true;
            }

            return _baseline;
        }
    }

    /// <summary>Gets each test's file and the lines it ran, or null.</summary>
    public Dictionary<string, TestCoverage>? Coverage
    {
        get
        {
            if (!_coverageRead)
            {
                _coverage = ReadCoverage();
                _coverageRead = true;
            }

            return _coverage;
        }
    }

    /// <summary>Gets each test's recent results.</summary>
    public Dictionary<string, HistoryEntry> History =>
        _history ??= Read("history.json", StoreJson.Default.DictionaryStringHistoryEntry) ?? new(StringComparer.Ordinal);

    /// <summary>Gets why the baseline cannot be used, or null when it can.</summary>
    public string? BaselineProblem(int dotnet)
    {
        var baseline = Baseline;
        if (baseline is null || string.IsNullOrEmpty(baseline.Sha))
        {
            return "there is no baseline yet";
        }

        if (baseline.Format != Format)
        {
            return "the baseline has another data format";
        }

        if (baseline.Dotnet != dotnet)
        {
            return $"the baseline was recorded with .NET {baseline.Dotnet}";
        }

        return Coverage is null ? "the coverage map is missing" : null;
    }

    /// <summary>Writes the coverage map, then the baseline that points at it.</summary>
    public void WriteBaseline(string sha, string framework, int dotnet, Dictionary<string, TestCoverage> tests)
    {
        Directory.CreateDirectory(Path);
        Atomic("coverage.json.gz", stream =>
        {
            using var gzip = new GZipStream(stream, CompressionLevel.Optimal, leaveOpen: true);
            JsonSerializer.Serialize(gzip, tests, StoreJson.Default.DictionaryStringTestCoverage);
        });
        _coverage = tests;
        _coverageRead = true;
        _baseline = new Baseline(Format, sha, DateTimeOffset.UtcNow, dotnet, framework, tests.Count);
        _baselineRead = true;
        Atomic("baseline.json", stream => JsonSerializer.Serialize(stream, _baseline, StoreJson.Default.Baseline));
    }

    /// <summary>Adds results to the history, and forgets tests not in <paramref name="keep"/> when given.</summary>
    public void UpdateHistory(IReadOnlyDictionary<string, TestResult> results, IReadOnlySet<string>? keep = null)
    {
        var history = new Dictionary<string, HistoryEntry>(StringComparer.Ordinal);
        foreach (var (key, entry) in History)
        {
            if (keep is null || keep.Contains(key))
            {
                history[key] = entry;
            }
        }

        foreach (var (key, result) in results)
        {
            List<bool> passed = history.TryGetValue(key, out var entry) ? [.. entry.Passed ?? [], result.Passed] : [result.Passed];
            history[key] = new HistoryEntry(result.File, passed[Math.Max(0, passed.Count - HistorySize)..], Math.Round(result.Duration, 6));
        }

        Directory.CreateDirectory(Path);
        Atomic("history.json", stream => JsonSerializer.Serialize(stream, history, StoreJson.Default.DictionaryStringHistoryEntry));
        _history = history;
    }

    private T? Read<T>(string name, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
        where T : class
    {
        var file = System.IO.Path.Combine(Path, name);
        try
        {
            using var stream = File.OpenRead(file);
            return JsonSerializer.Deserialize(stream, type);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private Dictionary<string, TestCoverage>? ReadCoverage()
    {
        var file = System.IO.Path.Combine(Path, "coverage.json.gz");
        try
        {
            using var stream = File.OpenRead(file);
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            return JsonSerializer.Deserialize(gzip, StoreJson.Default.DictionaryStringTestCoverage);
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Atomic(string name, Action<Stream> write)
    {
        var target = System.IO.Path.Combine(Path, name);
        var temp = $"{target}.{Environment.ProcessId}.tmp";
        try
        {
            using (var stream = File.Create(temp))
            {
                write(stream);
            }

            File.Move(temp, target, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
