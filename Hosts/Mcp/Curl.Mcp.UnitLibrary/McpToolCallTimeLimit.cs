using System.Globalization;

namespace Curl.Mcp;

/// <summary>Reads the longest time one tool call may take from <see cref="VariableName" /> (ADR-2073).</summary>
public static class McpToolCallTimeLimit
{
    /// <summary>The environment variable giving the limit in seconds.</summary>
    public const string VariableName = "CURL_MCP_CALL_TIMEOUT_SECONDS";

    /// <summary>The most seconds the variable may give: 86400, one day.</summary>
    public const int MaximumSeconds = 86_400;

    /// <summary>The limit the environment gives, or <see langword="null" /> when the variable is unset or empty.</summary>
    /// <param name="readEnvironmentVariable">Reads an environment variable, <see langword="null" /> when it is unset.</param>
    /// <returns>The limit.</returns>
    /// <exception cref="McpConfigurationException">The variable is not a whole number from 1 to <see cref="MaximumSeconds" />.</exception>
    public static TimeSpan? FromEnvironment(Func<string, string?> readEnvironmentVariable)
    {
        ArgumentNullException.ThrowIfNull(readEnvironmentVariable);
        string? value = readEnvironmentVariable(VariableName);
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) && seconds is > 0 and <= MaximumSeconds
            ? TimeSpan.FromSeconds(seconds)
            : throw new McpConfigurationException($"{VariableName} must be a whole number of seconds from 1 to {MaximumSeconds}; it is '{value}'.");
    }
}
