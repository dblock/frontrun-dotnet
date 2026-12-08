using System.Reflection;
using Frontrun.Core;
using Frontrun.MSTest;
using UnitTesting = Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Frontrun.Tests;

public sealed class MSTestRunTests : IDisposable
{
    private const string Add = "Frontrun.Tests.MSTestRunTests+Sample.Add";
    private const string Guess = "Frontrun.Tests.MSTestRunTests+Sample.Guess";

    private readonly TempRepo _repo = new();
    private readonly MSTestRun _run;

    public MSTestRunTests()
    {
        _repo.Commit();
        _run = MSTestRun.Load(new Fake(_repo.Root), new Dictionary<string, string>(), instrumented: () => true)!;
    }

    private Store Store => new(_repo.PathOf("obj/frontrun"));

    public void Dispose() => _repo.Dispose();

    [Fact]
    public void RecordsTheTestsOfTheTypesThatLoad()
    {
        Assert.True(_run.Includes(Add));
        Assert.True(_run.Includes("Unknown.Test"));
        Run(Add, UnitTesting.UnitTestOutcome.Passed);
        Run(Guess, UnitTesting.UnitTestOutcome.Inconclusive);
        _run.Finish();

        // The ignored test need not run for the run to be complete, and the inconclusive one has no result.
        Assert.NotNull(Store.Baseline);
        Assert.Equal([Recorder.Ambient, Add, Guess], Store.Coverage!.Keys.Order(StringComparer.Ordinal));
        Assert.Equal([Add], Store.History.Keys);
    }

    [Fact]
    public void IgnoresACleanupWithoutAStart()
    {
        _run.Cleanup(new Context(Add, UnitTesting.UnitTestOutcome.Passed));
        _run.Finish();
        Assert.False(Directory.Exists(Store.Path));
    }

    [Fact]
    public void FinishesOnce()
    {
        Run(Add, UnitTesting.UnitTestOutcome.Failed);
        _run.Finish();
        File.Delete(Path.Combine(Store.Path, "history.json"));
        _run.Finish();
        Assert.Empty(Store.History);
    }

    private void Run(string key, UnitTesting.UnitTestOutcome outcome)
    {
        var context = new Context(key, outcome);
        _run.Initialize(context);
        _run.Cleanup(context);
    }

    [UnitTesting.TestClass]
    public sealed class Sample
    {
        [UnitTesting.TestMethod]
        public void Add()
        {
        }

        [UnitTesting.TestMethod]
        public void Guess()
        {
        }

        [UnitTesting.TestMethod]
        [UnitTesting.Ignore]
        public void Ignored()
        {
        }
    }

    /// <summary>A test assembly whose other types fail to load.</summary>
    private sealed class Fake(string root) : Assembly
    {
        public override string Location => "";

        public override Module ManifestModule => typeof(Sample).Module;

        public override AssemblyName GetName() => new("Fake");

        public override object[] GetCustomAttributes(Type attributeType, bool inherit) =>
            attributeType.IsAssignableFrom(typeof(AssemblyMetadataAttribute)) ? new AssemblyMetadataAttribute[] { new(Session.ProjectDirectory, root) } : Array.CreateInstance(attributeType, 0) as object[] ?? [];

        public override Type[] GetTypes() => throw new ReflectionTypeLoadException([typeof(Sample), null], [new TypeLoadException()]);
    }

    private sealed class Context : UnitTesting.TestContext
    {
        public Context(string key, UnitTesting.UnitTestOutcome outcome)
        {
            var split = key.LastIndexOf('.');
            Properties["FullyQualifiedTestClassName"] = key[..split];
            Properties["TestName"] = key[(split + 1)..];
            Outcome = outcome;
        }

        public UnitTesting.UnitTestOutcome Outcome { get; }

        public override UnitTesting.UnitTestOutcome CurrentTestOutcome => Outcome;

        public override IDictionary<string, object?> Properties { get; } = new Dictionary<string, object?>();

        public override void AddResultFile(string fileName)
        {
        }

        public override void DisplayMessage(UnitTesting.MessageLevel messageLevel, string message)
        {
        }

        public override void Write(string? message)
        {
        }

        public override void Write(string format, params object?[] args)
        {
        }

        public override void WriteLine(string? message)
        {
        }

        public override void WriteLine(string format, params object?[] args)
        {
        }
    }
}
