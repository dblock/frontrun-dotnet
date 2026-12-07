namespace Frontrun.Core;

/// <summary>A problem with Frontrun's configuration or data, reported without failing the run.</summary>
internal sealed class FrontrunException(string message) : Exception(message);
