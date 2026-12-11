namespace Curl.Mcp;

/// <summary>
/// One local path found in an option's value, a value whose path cannot be checked before curl runs,
/// which the argument check refuses (ADR-0564), or a named pipe or Unix socket the option connects
/// through, which <see cref="McpLocalEndpointAllowList" /> judges in place of the root (ADR-1627).
/// </summary>
/// <param name="Path">The path, the value that names an uncheckable one, or the pipe or socket name.</param>
/// <param name="Uncheckable">Why the path cannot be checked; <see langword="null" /> when it is judged.</param>
/// <param name="IsLocalEndpoint">Whether <paramref name="Path" /> is a pipe or socket to connect through, judged by <c>CURL_MCP_SOCKETS</c> rather than <see cref="McpConfinementRoot.Check(string)" />.</param>
internal readonly record struct McpValuePath(string Path, string? Uncheckable = null, bool IsLocalEndpoint = false);
