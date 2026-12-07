using System.Collections;
using System.Globalization;
using System.Text.Json;

namespace Frontrun.Core;

/// <summary>Settings from <c>frontrun.json</c> in the test project and from the environment.</summary>
internal sealed class Settings
{
    public const string DefaultFile = "frontrun.json";

    /// <summary>The scopes of <c>FRONTRUN_ONLY</c>, with the last tier each runs.</summary>
    public static readonly IReadOnlyDictionary<string, int> Scopes = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["likely"] = 4,
        ["affected"] = 3,
    };

    public static readonly IReadOnlyList<string> DefaultIgnore = ["**/*.md", "docs/**"];

    public static readonly IReadOnlyList<string> DefaultFullRun =
    [
        "*.csproj", "*.fsproj", "*.vbproj", "*.sln", "*.slnx", "*.props", "*.targets",
        "global.json", "nuget.config", "packages.lock.json", "dotnet-tools.json",
        ".editorconfig", "*.globalconfig", "*.runsettings", "testconfig.json", "xunit.runner.json",
    ];

    private static readonly string[] Keys = ["dir", "record", "failedRuns", "ignore", "fullRun"];

    public Settings(string root, string file = DefaultFile)
    {
        Root = Path.GetFullPath(root);
        File = Path.GetFullPath(file, Root);
    }

    /// <summary>Gets the test project folder.</summary>
    public string Root { get; }

    /// <summary>Gets the configuration file.</summary>
    public string File { get; }

    /// <summary>Gets the data folder, relative to <see cref="Root"/>.</summary>
    public string Dir { get; private set; } = Path.Combine("obj", "frontrun");

    public bool Enabled { get; private set; } = true;

    public bool Record { get; private set; } = true;

    /// <summary>Gets how many recent runs count when a test failed recently.</summary>
    public int FailedRuns { get; private set; } = 1;

    /// <summary>Gets globs of changed paths to ignore.</summary>
    public IReadOnlyList<string> Ignore { get; private set; } = DefaultIgnore;

    /// <summary>Gets globs of changed paths that mean every test.</summary>
    public IReadOnlyList<string> FullRun { get; private set; } = DefaultFullRun;

    /// <summary>Gets the <c>FRONTRUN_ONLY</c> scope, or null to run every test.</summary>
    public string? Only { get; private set; }

    /// <summary>Gets the absolute data folder.</summary>
    public string DataPath => Path.GetFullPath(Dir, Root);

    /// <summary>Gets whether this run records coverage.</summary>
    public bool Records => Enabled && Record;

    /// <summary>Loads <c>frontrun.json</c>, or the file <c>FRONTRUN_CONFIG</c> names, then the environment.</summary>
    public static Settings Load(string root, IReadOnlyDictionary<string, string> env)
    {
        var named = Value(env, "FRONTRUN_CONFIG");
        var settings = new Settings(root, named ?? DefaultFile);
        if (System.IO.File.Exists(settings.File))
        {
            settings.Apply(System.IO.File.ReadAllText(settings.File), Path.GetFileName(settings.File));
        }
        else if (named is not null)
        {
            throw new FrontrunException($"{named} does not exist.");
        }

        settings.ApplyEnvironment(env);
        return settings;
    }

    /// <summary>Gets the environment variables of this process.</summary>
    public static IReadOnlyDictionary<string, string> Environment()
    {
        var env = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in System.Environment.GetEnvironmentVariables())
        {
            env[(string)entry.Key] = entry.Value as string ?? "";
        }

        return env;
    }

    /// <summary>Applies settings from JSON such as <c>frontrun.json</c>.</summary>
    public void Apply(string json, string source)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException e)
        {
            throw new FrontrunException($"{source} is not valid JSON: {e.Message}");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new FrontrunException($"{source} must be an object.");
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                var value = property.Value;
                switch (property.Name)
                {
                    case "dir":
                        SetDir(value.ValueKind == JsonValueKind.String ? value.GetString() : null);
                        break;
                    case "record":
                        Record = value.ValueKind switch
                        {
                            JsonValueKind.True => true,
                            JsonValueKind.False => false,
                            _ => throw new FrontrunException("record must be true or false."),
                        };
                        break;
                    case "failedRuns":
                        SetFailedRuns(value.GetRawText());
                        break;
                    case "ignore":
                        Ignore = Globs(value, "ignore");
                        break;
                    case "fullRun":
                        FullRun = Globs(value, "fullRun");
                        break;
                    default:
                        throw new FrontrunException($"{source} has an unknown key {property.Name}; use {string.Join(", ", Keys)}.");
                }
            }
        }
    }

    /// <summary>Applies <c>FRONTRUN</c>, <c>FRONTRUN_RECORD</c>, <c>FRONTRUN_DIR</c>, <c>FRONTRUN_FAILED_RUNS</c>, and <c>FRONTRUN_ONLY</c>.</summary>
    public void ApplyEnvironment(IReadOnlyDictionary<string, string> env)
    {
        if (Value(env, "FRONTRUN") is { } enabled)
        {
            Enabled = Boolean(enabled, "FRONTRUN");
        }

        if (Value(env, "FRONTRUN_RECORD") is { } record)
        {
            Record = Boolean(record, "FRONTRUN_RECORD");
        }

        if (Value(env, "FRONTRUN_DIR") is { } dir)
        {
            SetDir(dir);
        }

        if (Value(env, "FRONTRUN_FAILED_RUNS") is { } failedRuns)
        {
            SetFailedRuns(failedRuns);
        }

        if (Value(env, "FRONTRUN_ONLY") is { } only)
        {
            if (!Scopes.ContainsKey(only))
            {
                throw new FrontrunException($"FRONTRUN_ONLY must be likely or affected, not \"{only}\".");
            }

            Only = only;
        }
    }

    private static string? Value(IReadOnlyDictionary<string, string> env, string name) =>
        env.TryGetValue(name, out var value) && !string.IsNullOrEmpty(value) ? value : null;

    private static bool Boolean(string value, string name) => value.ToLowerInvariant() switch
    {
        "1" or "true" or "yes" or "on" => true,
        "0" or "false" or "no" or "off" => false,
        _ => throw new FrontrunException($"{name} must be 1 or 0, not \"{value}\"."),
    };

    private static IReadOnlyList<string> Globs(JsonElement value, string name)
    {
        if (value.ValueKind == JsonValueKind.Array && value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String && item.GetString()!.Length > 0))
        {
            return [.. value.EnumerateArray().Select(item => item.GetString()!)];
        }

        throw new FrontrunException($"{name} must be a list of globs.");
    }

    private void SetDir(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new FrontrunException("dir must be a path.");
        }

        Dir = value;
    }

    private void SetFailedRuns(string value)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1)
        {
            throw new FrontrunException($"failedRuns must be a whole number of at least 1, not {value}.");
        }

        FailedRuns = number;
    }
}
