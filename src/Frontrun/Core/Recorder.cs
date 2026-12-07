using System.Text.Json;

namespace Frontrun.Core;

/// <summary>Attributes probe hits to the current test, which follows <c>await</c> and <c>Task.Run</c>.</summary>
internal static class Recorder
{
    /// <summary>The coverage key of lines that ran outside any test, which every test may depend on.</summary>
    public const string Ambient = "";

    private static readonly Lock Gate = new();
    private static readonly AsyncLocal<Scope?> Current = new();
    private static readonly List<Scope> Running = [];
    private static Module[] _modules = [];
    private static Scope _ambient = new();

    /// <summary>Gets or sets how to find the current test's scope when no <see cref="Begin"/> set one, such as in a test class constructor.</summary>
    public static Func<Scope?>? Resolve { get; set; }

    /// <summary>Gets whether any instrumented module registered.</summary>
    public static bool Instrumented => Volatile.Read(ref _modules).Length > 0;

    public static int Register(string points)
    {
        var module = Module.Parse(points);
        lock (Gate)
        {
            var modules = new Module[_modules.Length + 1];
            _modules.CopyTo(modules, 0);
            modules[^1] = module;
            Volatile.Write(ref _modules, modules);
            return modules.Length - 1;
        }
    }

    public static void Hit(int module, int point)
    {
        if ((Current.Value ?? Resolve?.Invoke()) is { } scope)
        {
            scope.Mark(module, point);
            return;
        }

        // A hit outside any test, such as on a timer or in a static constructor, belongs to every test running now.
        lock (Gate)
        {
            if (Running.Count == 0)
            {
                _ambient.Mark(module, point);
            }

            foreach (var running in Running)
            {
                running.Mark(module, point);
            }
        }
    }

    /// <summary>Starts attributing hits in this execution context to a test.</summary>
    public static Scope Begin()
    {
        var scope = Track(new Scope());
        Current.Value = scope;
        return scope;
    }

    /// <summary>Marks a test as running, so that it gets hits outside any test, without changing the current test.</summary>
    public static Scope Track(Scope scope)
    {
        lock (Gate)
        {
            Running.Add(scope);
        }

        return scope;
    }

    /// <summary>Stops attributing hits to a test, and gets the lines it ran.</summary>
    /// <param name="scope">The test's scope.</param>
    /// <param name="relative">Maps a source path to a path relative to the repository root, or null to leave it out.</param>
    public static Dictionary<string, int[]> End(Scope scope, Func<string, string?> relative)
    {
        lock (Gate)
        {
            Running.Remove(scope);
        }

        if (Current.Value == scope)
        {
            Current.Value = null;
        }

        return scope.Lines(Volatile.Read(ref _modules), relative);
    }

    /// <summary>Gets the lines that ran outside any test, and starts collecting them again.</summary>
    public static Dictionary<string, int[]> TakeAmbient(Func<string, string?> relative)
    {
        Scope ambient;
        lock (Gate)
        {
            ambient = _ambient;
            _ambient = new Scope();
        }

        return ambient.Lines(Volatile.Read(ref _modules), relative);
    }

    internal static int PointCount(int module)
    {
        var modules = Volatile.Read(ref _modules);
        return (uint)module < (uint)modules.Length ? modules[module].Count : 0;
    }

    /// <summary>The hits of one test.</summary>
    internal sealed class Scope
    {
        private readonly Lock _gate = new();
        private bool[]?[] _hits = [];

        public void Mark(int module, int point)
        {
            var hits = Volatile.Read(ref _hits);
            var points = (uint)module < (uint)hits.Length ? hits[module] : null;
            points ??= Allocate(module);
            if ((uint)point < (uint)points.Length)
            {
                points[point] = true;
            }
        }

        public Dictionary<string, int[]> Lines(Module[] modules, Func<string, string?> relative)
        {
            var files = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
            var hits = Volatile.Read(ref _hits);
            for (var module = 0; module < hits.Length && module < modules.Length; module++)
            {
                if (hits[module] is not { } points)
                {
                    continue;
                }

                for (var point = 0; point < points.Length; point++)
                {
                    if (points[point] && modules[module].Point(point, relative) is ({ } path, var start, var end))
                    {
                        if (!files.TryGetValue(path, out var lines))
                        {
                            files[path] = lines = [];
                        }

                        for (var line = start; line <= end; line++)
                        {
                            lines.Add(line);
                        }
                    }
                }
            }

            return files.ToDictionary(file => file.Key, file => file.Value.ToArray(), StringComparer.Ordinal);
        }

        private bool[] Allocate(int module)
        {
            lock (_gate)
            {
                var hits = _hits;
                if (module >= hits.Length)
                {
                    Array.Resize(ref hits, module + 1);
                }

                var points = hits[module] ??= new bool[PointCount(module)];
                Volatile.Write(ref _hits, hits);
                return points;
            }
        }
    }

    /// <summary>The files and line ranges of an instrumented module's probes.</summary>
    internal sealed class Module(string[] files, int[] points)
    {
        private readonly string?[] _relative = new string?[files.Length];
        private readonly bool[] _mapped = new bool[files.Length];

        public int Count => points.Length / 3;

        public static Module Parse(string json)
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                var files = root.GetProperty("files").EnumerateArray().Select(file => file.GetString() ?? "").ToArray();
                var points = root.GetProperty("points").EnumerateArray().Select(point => point.GetInt32()).ToArray();
                if (points.Length % 3 == 0 && points.Where((_, index) => index % 3 == 0).All(file => (uint)file < (uint)files.Length))
                {
                    return new Module(files, points);
                }
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
            {
            }

            Log.WarnOnce("an instrumented assembly has invalid coverage data, so its coverage is not recorded.");
            return new Module([], []);
        }

        public (string? Path, int Start, int End) Point(int point, Func<string, string?> relative)
        {
            var file = points[point * 3];
            lock (_mapped)
            {
                if (!_mapped[file])
                {
                    _relative[file] = relative(files[file]);
                    _mapped[file] = true;
                }
            }

            return (_relative[file], points[point * 3 + 1], points[point * 3 + 2]);
        }
    }
}
