using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;

namespace Frontrun.Core;

/// <summary>Matches paths relative to the repository root, with <c>/</c> separators, against globs.</summary>
/// <remarks>A glob without <c>/</c> matches a file name in any folder, as in <c>.gitignore</c>. <c>*</c> and <c>?</c> stay within one folder, <c>**</c> crosses folders, and matching ignores case.</remarks>
internal static class Glob
{
    private static readonly ConcurrentDictionary<string, Regex> Cache = new(StringComparer.Ordinal);

    public static bool IsMatch(string glob, string path) => Cache.GetOrAdd(glob, Compile).IsMatch(path);

    public static bool IsMatch(IEnumerable<string> globs, string path) => globs.Any(glob => IsMatch(glob, path));

    private static Regex Compile(string glob)
    {
        var pattern = new StringBuilder("^");
        if (!glob.Contains('/', StringComparison.Ordinal))
        {
            pattern.Append("(?:.*/)?");
        }

        for (var i = 0; i < glob.Length; i++)
        {
            var c = glob[i];
            if (c == '*' && i + 1 < glob.Length && glob[i + 1] == '*')
            {
                var slashAfter = i + 2 < glob.Length && glob[i + 2] == '/';
                var atStart = i == 0 || glob[i - 1] == '/';
                if (atStart && slashAfter)
                {
                    pattern.Append("(?:.*/)?");
                    i += 2;
                }
                else if (atStart && i + 2 == glob.Length && i > 0)
                {
                    pattern.Length -= 1;
                    pattern.Append("(?:/.*)?");
                    i += 1;
                }
                else
                {
                    pattern.Append(".*");
                    i += 1;
                }
            }
            else if (c == '*')
            {
                pattern.Append("[^/]*");
            }
            else if (c == '?')
            {
                pattern.Append("[^/]");
            }
            else
            {
                pattern.Append(Regex.Escape(c.ToString()));
            }
        }

        pattern.Append('$');
        return new Regex(pattern.ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
