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
        _run = MSTestRun.Load(new Fake(_repo.Root), new Dictionary<string, string>(), instrumented: () => true, idleDelay: TimeSpan.FromMilliseconds(50))!;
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
    public void FinishesAfterTheLastTestWithoutAnExit()
    {
        Run(Add, UnitTesting.UnitTestOutcome.Passed);

        // Another test has yet to start, so the run goes on.
        Thread.Sleep(300);
        Assert.Null(Store.Baseline);

        Run(Guess, UnitTesting.UnitTestOutcome.Passed);
        Assert.True(SpinWait.SpinUntil(() => Store.Baseline is not null, TimeSpan.FromSeconds(30)));
        Assert.Equal([Add, Guess], Store.History.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void FinishesWhenTheLastTestFinishes()
    {
        var run = Load(TimeSpan.FromHours(1), typeof(Sample));
        Run(run, Add, UnitTesting.UnitTestOutcome.Passed);
        Assert.Null(Store.Baseline);
        Run(run, Guess, UnitTesting.UnitTestOutcome.Passed);

        // The ignored test does not run, and no timer or exit is needed.
        Assert.NotNull(Store.Baseline);
    }

    [Fact]
    public void FinishesAfterTheLastDataRow()
    {
        var run = Load(TimeSpan.FromHours(1), typeof(Rowed));
        var count = "Frontrun.Tests.MSTestRunTests+Rowed.Count";
        Run(run, count, UnitTesting.UnitTestOutcome.Passed);
        Assert.Null(Store.Baseline);
        Run(run, count, UnitTesting.UnitTestOutcome.Passed);
        Assert.NotNull(Store.Baseline);
    }

    [Fact]
    public void FinishesAfterAnIdleTimeWhenTheRowsAreNotKnown()
    {
        var run = Load(TimeSpan.FromMilliseconds(50), typeof(Dynamic));
        Run(run, "Frontrun.Tests.MSTestRunTests+Dynamic.Count", UnitTesting.UnitTestOutcome.Passed);
        Assert.True(SpinWait.SpinUntil(() => Store.Baseline is not null, TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void WaitsForTheNextDataRow()
    {
        Run(Add, UnitTesting.UnitTestOutcome.Passed);
        var context = new Context(Guess, UnitTesting.UnitTestOutcome.Passed);
        _run.Initialize(context);
        Thread.Sleep(300);
        Assert.Null(Store.Baseline);
        _run.Cleanup(context);
        Assert.True(SpinWait.SpinUntil(() => Store.Baseline is not null, TimeSpan.FromSeconds(30)));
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

    private MSTestRun Load(TimeSpan idleDelay, params Type[] types) =>
        MSTestRun.Load(new Fake(_repo.Root, types), new Dictionary<string, string>(), instrumented: () => true, idleDelay: idleDelay)!;

    private void Run(string key, UnitTesting.UnitTestOutcome outcome) => Run(_run, key, outcome);

    private static void Run(MSTestRun run, string key, UnitTesting.UnitTestOutcome outcome)
    {
        var context = new Context(key, outcome);
        run.Initialize(context);
        run.Cleanup(context);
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

    [UnitTesting.TestClass]
    public sealed class Rowed
    {
        [UnitTesting.TestMethod]
        [UnitTesting.DataRow(1)]
        [UnitTesting.DataRow(2)]
        public void Count(int count)
        {
        }
    }

    [UnitTesting.TestClass]
    public sealed class Dynamic
    {
        [UnitTesting.TestMethod]
        [UnitTesting.DynamicData("Rows")]
        public void Count(int count)
        {
        }

        public static IEnumerable<object[]> Rows => [[1], [2]];
    }

    /// <summary>A test assembly whose other types fail to load.</summary>
    private sealed class Fake(string root, params Type[] types) : Assembly
    {
        public override string Location => "";

        public override Module ManifestModule => typeof(Sample).Module;

        public override AssemblyName GetName() => new("Fake");

        public override object[] GetCustomAttributes(Type attributeType, bool inherit) =>
            attributeType.IsAssignableFrom(typeof(AssemblyMetadataAttribute)) ? new AssemblyMetadataAttribute[] { new(Session.ProjectDirectory, root) } : Array.CreateInstance(attributeType, 0) as object[] ?? [];

        public override Type[] GetTypes() => throw new ReflectionTypeLoadException([.. (types.Length == 0 ? [typeof(Sample)] : types), null], [new TypeLoadException()]);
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
