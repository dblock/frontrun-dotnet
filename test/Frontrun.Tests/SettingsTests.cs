using Frontrun.Core;

namespace Frontrun.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly TempRepo _repo = new(init: false);

    public void Dispose() => _repo.Dispose();

    private static Dictionary<string, string> Env(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    [Fact]
    public void HasDefaults()
    {
        var settings = Settings.Load(_repo.Root, Env());
        Assert.True(settings.Enabled);
        Assert.True(settings.Record);
        Assert.True(settings.Records);
        Assert.Equal(1, settings.FailedRuns);
        Assert.Null(settings.Only);
        Assert.Equal(Settings.DefaultIgnore, settings.Ignore);
        Assert.Equal(Settings.DefaultFullRun, settings.FullRun);
        Assert.Equal(Path.Combine(_repo.Root, "obj", "frontrun"), settings.DataPath);
        Assert.Equal(Path.Combine(_repo.Root, "frontrun.json"), settings.File);
    }

    [Fact]
    public void ReadsTheFile()
    {
        _repo.Write("frontrun.json", """
            {
              // Comments and trailing commas are allowed.
              "dir": "data",
              "record": false,
              "failedRuns": 3,
              "ignore": ["*.txt"],
              "fullRun": ["*.yml"],
            }
            """);
        var settings = Settings.Load(_repo.Root, Env());
        Assert.Equal(Path.Combine(_repo.Root, "data"), settings.DataPath);
        Assert.False(settings.Record);
        Assert.False(settings.Records);
        Assert.Equal(3, settings.FailedRuns);
        Assert.Equal(["*.txt"], settings.Ignore);
        Assert.Equal(["*.yml"], settings.FullRun);
    }

    [Fact]
    public void ReadsTheEnvironment()
    {
        _repo.Write("frontrun.json", """{ "failedRuns": 3 }""");
        var settings = Settings.Load(_repo.Root, Env(("FRONTRUN", "off"), ("FRONTRUN_RECORD", "0"), ("FRONTRUN_DIR", "other"), ("FRONTRUN_FAILED_RUNS", "2"), ("FRONTRUN_ONLY", "affected")));
        Assert.False(settings.Enabled);
        Assert.False(settings.Record);
        Assert.Equal(Path.Combine(_repo.Root, "other"), settings.DataPath);
        Assert.Equal(2, settings.FailedRuns);
        Assert.Equal("affected", settings.Only);
    }

    [Fact]
    public void IgnoresEmptyVariables()
    {
        var settings = Settings.Load(_repo.Root, Env(("FRONTRUN", ""), ("FRONTRUN_ONLY", ""), ("FRONTRUN_CONFIG", "")));
        Assert.True(settings.Enabled);
        Assert.Null(settings.Only);
    }

    [Fact]
    public void ReadsANamedFile()
    {
        _repo.Write("config/frontrun.json", """{ "failedRuns": 4 }""");
        var settings = Settings.Load(_repo.Root, Env(("FRONTRUN_CONFIG", "config/frontrun.json")));
        Assert.Equal(4, settings.FailedRuns);
        Assert.Equal(Path.GetFullPath(_repo.PathOf("config/frontrun.json")), settings.File);
    }

    [Fact]
    public void RequiresANamedFile()
    {
        var error = Assert.Throws<FrontrunException>(() => Settings.Load(_repo.Root, Env(("FRONTRUN_CONFIG", "missing.json"))));
        Assert.Equal("missing.json does not exist.", error.Message);
    }

    [Theory]
    [InlineData("[]", "frontrun.json must be an object.")]
    [InlineData("{", "frontrun.json is not valid JSON:")]
    [InlineData("""{ "other": 1 }""", "frontrun.json has an unknown key other; use dir, record, failedRuns, ignore, fullRun.")]
    [InlineData("""{ "dir": "" }""", "dir must be a path.")]
    [InlineData("""{ "dir": 1 }""", "dir must be a path.")]
    [InlineData("""{ "record": "yes" }""", "record must be true or false.")]
    [InlineData("""{ "failedRuns": 0 }""", "failedRuns must be a whole number of at least 1, not 0.")]
    [InlineData("""{ "failedRuns": 1.5 }""", "failedRuns must be a whole number of at least 1, not 1.5.")]
    [InlineData("""{ "failedRuns": "2" }""", "failedRuns must be a whole number of at least 1, not \"2\".")]
    [InlineData("""{ "ignore": "*.md" }""", "ignore must be a list of globs.")]
    [InlineData("""{ "fullRun": [""] }""", "fullRun must be a list of globs.")]
    [InlineData("""{ "fullRun": [1] }""", "fullRun must be a list of globs.")]
    public void RejectsInvalidFiles(string json, string message)
    {
        _repo.Write("frontrun.json", json);
        var error = Assert.Throws<FrontrunException>(() => Settings.Load(_repo.Root, Env()));
        Assert.StartsWith(message, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("FRONTRUN", "maybe", "FRONTRUN must be 1 or 0, not \"maybe\".")]
    [InlineData("FRONTRUN_RECORD", "2", "FRONTRUN_RECORD must be 1 or 0, not \"2\".")]
    [InlineData("FRONTRUN_FAILED_RUNS", "-1", "failedRuns must be a whole number of at least 1, not -1.")]
    [InlineData("FRONTRUN_ONLY", "all", "FRONTRUN_ONLY must be likely or affected, not \"all\".")]
    public void RejectsInvalidVariables(string name, string value, string message)
    {
        var error = Assert.Throws<FrontrunException>(() => Settings.Load(_repo.Root, Env((name, value))));
        Assert.Equal(message, error.Message);
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("TRUE", true)]
    [InlineData("yes", true)]
    [InlineData("On", true)]
    [InlineData("0", false)]
    [InlineData("false", false)]
    [InlineData("NO", false)]
    [InlineData("off", false)]
    public void ReadsBooleanVariables(string value, bool expected)
    {
        _repo.Write("frontrun.json", """{ "record": true }""");
        var settings = Settings.Load(_repo.Root, Env(("FRONTRUN_RECORD", value), ("FRONTRUN", "")));
        Assert.Equal(expected, settings.Record);
        Assert.True(settings.Enabled);
    }

    [Fact]
    public void ReadsTheProcessEnvironment()
    {
        Environment.SetEnvironmentVariable("FRONTRUN_SETTINGS_TEST", "value");
        Assert.Equal("value", Settings.Environment()["FRONTRUN_SETTINGS_TEST"]);
    }
}
