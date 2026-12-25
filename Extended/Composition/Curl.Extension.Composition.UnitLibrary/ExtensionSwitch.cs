namespace Curl.Extension.Composition;

/// <summary>
/// The switch that turns every extension off, option extensions and extended protocols alike, leaving
/// exactly upstream curl's options and protocol handlers (ADR-0999).
/// </summary>
public static class ExtensionSwitch
{
    /// <summary>The environment variable that turns every extension off when set to <c>0</c>.</summary>
    public const string Variable = "CURL_EXTENSIONS";

    /// <summary>Reports whether extensions are on: <see cref="Variable" /> is anything but <c>0</c>.</summary>
    /// <param name="readEnvironmentVariable">Reads the run's environment.</param>
    /// <returns><see langword="false" /> when <see cref="Variable" /> is <c>0</c>; otherwise <see langword="true" />.</returns>
    public static bool AreOn(Func<string, string?> readEnvironmentVariable)
    {
        ArgumentNullException.ThrowIfNull(readEnvironmentVariable);
        return readEnvironmentVariable(Variable) != "0";
    }
}
