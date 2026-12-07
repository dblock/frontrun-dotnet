using System.Reflection;

namespace Frontrun;

/// <summary>Describes the Frontrun library.</summary>
public static class FrontrunInfo
{
    /// <summary>Gets the version of the Frontrun library, such as <c>0.1.0</c>.</summary>
    public static string Version { get; } = ReadVersion();

    private static string ReadVersion()
    {
        var version = typeof(FrontrunInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var metadata = version.IndexOf('+', StringComparison.Ordinal);
        return metadata < 0 ? version : version[..metadata];
    }
}
