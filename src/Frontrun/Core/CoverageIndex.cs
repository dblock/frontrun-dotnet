namespace Frontrun.Core;

/// <summary>Finds the tests that ran a line of a file, from a coverage map.</summary>
internal sealed class CoverageIndex
{
    private readonly Dictionary<string, Dictionary<int, List<string>>> _files = new(StringComparer.Ordinal);

    public CoverageIndex(IReadOnlyDictionary<string, TestCoverage>? coverage)
    {
        foreach (var (key, test) in coverage ?? new Dictionary<string, TestCoverage>())
        {
            foreach (var (path, lines) in test.Lines ?? [])
            {
                if (!_files.TryGetValue(path, out var file))
                {
                    _files[path] = file = [];
                }

                foreach (var line in lines ?? [])
                {
                    if (!file.TryGetValue(line, out var keys))
                    {
                        file[line] = keys = [];
                    }

                    keys.Add(key);
                }
            }
        }
    }

    /// <summary>Gets the tests that ran any of the lines.</summary>
    public IReadOnlySet<string> Keys(string path, IEnumerable<int> lines)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        if (_files.TryGetValue(path, out var file))
        {
            foreach (var line in lines)
            {
                if (file.TryGetValue(line, out var found))
                {
                    keys.UnionWith(found);
                }
            }
        }

        return keys;
    }
}
