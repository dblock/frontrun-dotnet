using System.Collections.Concurrent;

namespace Frontrun.Core;

/// <summary>Prints Frontrun's messages to standard error.</summary>
internal static class Log
{
    private static readonly ConcurrentDictionary<string, bool> Warned = new(StringComparer.Ordinal);

    /// <summary>Gets or sets where messages go, standard error by default.</summary>
    public static TextWriter Writer { get; set; } = Console.Error;

    /// <summary>Prints a message.</summary>
    public static void Info(string message) => Writer.WriteLine($"frontrun: {message}");

    /// <summary>Prints a warning once per message.</summary>
    public static void WarnOnce(string message)
    {
        if (Warned.TryAdd(message, true))
        {
            Info(message);
        }
    }

    /// <summary>Forgets the warnings printed so far.</summary>
    public static void Reset() => Warned.Clear();
}
