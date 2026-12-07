using Frontrun.Core;

namespace Frontrun.Tests;

public class GlobTests
{
    [Theory]
    [InlineData("*.csproj", "App.csproj", true)]
    [InlineData("*.csproj", "src/App/App.csproj", true)]
    [InlineData("*.csproj", "src/App/App.cs", false)]
    [InlineData("nuget.config", "NuGet.Config", true)]
    [InlineData("**/*.md", "README.md", true)]
    [InlineData("**/*.md", "docs/a/b.md", true)]
    [InlineData("docs/**", "docs/a/b.cs", true)]
    [InlineData("docs/**", "docs", true)]
    [InlineData("docs/**", "src/docs/a.cs", false)]
    [InlineData("src/*.cs", "src/A.cs", true)]
    [InlineData("src/*.cs", "src/a/A.cs", false)]
    [InlineData("src/**/A.cs", "src/A.cs", true)]
    [InlineData("src/**/A.cs", "src/x/y/A.cs", true)]
    [InlineData("src/a**b.cs", "src/a/x/b.cs", true)]
    [InlineData("?.cs", "a.cs", true)]
    [InlineData("?.cs", "ab.cs", false)]
    [InlineData("a+b.cs", "a+b.cs", true)]
    [InlineData("a+b.cs", "aab.cs", false)]
    public void MatchesPaths(string glob, string path, bool expected) => Assert.Equal(expected, Glob.IsMatch(glob, path));

    [Fact]
    public void MatchesAnyGlob()
    {
        Assert.True(Glob.IsMatch(["*.md", "*.cs"], "a.cs"));
        Assert.False(Glob.IsMatch(["*.md"], "a.cs"));
    }
}
