namespace Curl.Mcp;

/// <summary>
/// The named pipes and Unix domain sockets the <c>curl</c> tool may connect through,
/// <c>CURL_MCP_SOCKETS</c> (ADR-1626): the values of <c>--npipe</c>, <c>--unix-socket</c> and
/// <c>--abstract-unix-socket</c>. Such an endpoint is not a file to read or write, so
/// <c>CURL_MCP_ROOT</c> does not judge it; it can reach a privileged local service (the Docker engine's
/// pipe or socket), so it is refused unless the operator lists it here. Entries are separated by
/// <see cref="Path.PathSeparator" />; an entry matches a value equal to it, ordinally, or, when it ends
/// in <c>*</c>, every value starting with the text before the <c>*</c>. Unset, it lists nothing.
/// </summary>
public sealed class McpLocalEndpointAllowList
{
    /// <summary>The environment variable that lists the allowed pipes and sockets.</summary>
    public const string VariableName = "CURL_MCP_SOCKETS";

    private const char PrefixMarker = '*';

    private readonly string[] entries;

    /// <summary>Creates the list from its entries; empty entries are dropped.</summary>
    /// <param name="entries">The pipe and socket names, each exact or ending in <c>*</c> for a prefix.</param>
    public McpLocalEndpointAllowList(IEnumerable<string> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        this.entries = [.. entries.Where(entry => !string.IsNullOrEmpty(entry))];
    }

    /// <summary>The list with no entries, which refuses every pipe and socket: <c>CURL_MCP_SOCKETS</c> unset.</summary>
    public static McpLocalEndpointAllowList None { get; } = new([]);

    /// <summary>The entries, as the variable gave them, without the empty ones.</summary>
    public IReadOnlyList<string> Entries => entries;

    /// <summary>Reads <c>CURL_MCP_SOCKETS</c> through <paramref name="readVariable" />; unset is <see cref="None" />.</summary>
    /// <param name="readVariable">Reads an environment variable by name, returning <see langword="null" /> when it is unset.</param>
    /// <returns>The list the variable names.</returns>
    public static McpLocalEndpointAllowList FromEnvironment(Func<string, string?> readVariable)
    {
        ArgumentNullException.ThrowIfNull(readVariable);
        string? value = readVariable(VariableName);
        return value is null ? None : new McpLocalEndpointAllowList(value.Split(Path.PathSeparator));
    }

    /// <summary>
    /// The reason a refusal of <paramref name="endpoint" />, given to <paramref name="option" />, carries
    /// to the client: it names the variable that would allow it and how to write it.
    /// </summary>
    /// <param name="option">The option as the user wrote it, e.g. <c>--npipe</c>.</param>
    /// <param name="endpoint">The pipe or socket name the option was given.</param>
    /// <returns>The reason, beginning with the option and the name.</returns>
    public static string RefusalReason(string option, string endpoint) =>
        $"{option} '{endpoint}' names a local named pipe or socket, which {McpConfinementRoot.VariableName} does not confine and {VariableName} does not list; "
        + $"the server connects only through the pipes and sockets {VariableName} lists ('{Path.PathSeparator}'-separated; an entry ending in {PrefixMarker} matches every name it starts).";

    /// <summary>Whether the <c>curl</c> tool may connect through <paramref name="endpoint" />.</summary>
    /// <param name="endpoint">The pipe or socket name as an option gives it.</param>
    /// <returns><see langword="true" /> when an entry matches it.</returns>
    public bool Allows(string endpoint)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return entries.Any(entry => Matches(entry, endpoint));
    }

    private static bool Matches(string entry, string endpoint) =>
        entry[^1] == PrefixMarker
            ? endpoint.StartsWith(entry[..^1], StringComparison.Ordinal)
            : string.Equals(entry, endpoint, StringComparison.Ordinal);
}
