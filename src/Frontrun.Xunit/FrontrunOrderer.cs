using Xunit.Sdk;
using Xunit.v3;

namespace Frontrun.Xunit;

/// <summary>Orders test collections, classes, methods, and cases by how likely they are to fail, which the package's build targets register.</summary>
/// <remarks>Without Frontrun data, it keeps xUnit's default order. A collection's or class's own orderer takes precedence.</remarks>
public sealed class FrontrunOrderer : ITestCollectionOrderer, ITestClassOrderer, ITestMethodOrderer, ITestCaseOrderer
{
    private static readonly DefaultTestCollectionOrderer Collections = DefaultTestCollectionOrderer.Instance;
    private static readonly DefaultTestClassOrderer Classes = DefaultTestClassOrderer.Instance;
    private static readonly DefaultTestMethodOrderer Methods = DefaultTestMethodOrderer.Instance;
    private static readonly DefaultTestCaseOrderer Cases = DefaultTestCaseOrderer.Instance;

    /// <inheritdoc/>
    public IReadOnlyCollection<TTestCollection> OrderTestCollections<TTestCollection>(IReadOnlyCollection<TTestCollection> testCollections)
        where TTestCollection : ITestCollection =>
        Order(Collections.OrderTestCollections(testCollections), collection => collection.UniqueID);

    /// <inheritdoc/>
    public IReadOnlyCollection<TTestClass?> OrderTestClasses<TTestClass>(IReadOnlyCollection<TTestClass?> testClasses)
        where TTestClass : notnull, ITestClass =>
        Order(Classes.OrderTestClasses(testClasses), testClass => testClass?.UniqueID);

    /// <inheritdoc/>
    public IReadOnlyCollection<TTestMethod?> OrderTestMethods<TTestMethod>(IReadOnlyCollection<TTestMethod?> testMethods)
        where TTestMethod : notnull, ITestMethod =>
        Order(Methods.OrderTestMethods(testMethods), testMethod => testMethod?.UniqueID);

    /// <inheritdoc/>
    public IReadOnlyCollection<TTestCase> OrderTestCases<TTestCase>(IReadOnlyCollection<TTestCase> testCases)
        where TTestCase : notnull, ITestCase
    {
        var ordered = Cases.OrderTestCases(testCases);
        if (XunitRun.Current is not { Ranker: { } ranker } run)
        {
            return ordered;
        }

        return [.. ordered.OrderBy(testCase => ranker.SortKey(testCase.TestCaseDisplayName, run.Session.Relative(testCase.SourceFilePath), testCase.UniqueID))];
    }

    /// <summary>Orders groups by their best tier, then their total duration, then the seed, keeping groups without an ID last.</summary>
    private static IReadOnlyCollection<T> Order<T>(IReadOnlyCollection<T> groups, Func<T, string?> id)
    {
        if (XunitRun.Current is not { Ranker: { } ranker } run)
        {
            return groups;
        }

        return [.. groups.OrderBy(group => id(group) is { } key ? (0, ranker.GroupKey(key, run.Members(key))) : (1, default))];
    }
}
