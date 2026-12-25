namespace Curl.Extended.Protocol.McpClient.Stdio;

/// <summary>
/// A running local MCP server process seen through its standard streams (Model Context Protocol
/// 2025-06-18, "Base Protocol &gt; Transports &gt; stdio"). Its standard error is the server's log,
/// seen here only when it was started piped.
/// </summary>
public interface IMcpServerProcess : IDisposable
{
    /// <summary>The server's standard input, which the client writes messages to.</summary>
    Stream StandardInput { get; }

    /// <summary>The server's standard output, which the client reads messages from.</summary>
    Stream StandardOutput { get; }

    /// <summary>The server's standard error, or <see langword="null"/> when it is left on the client's own.</summary>
    Stream? StandardError { get; }

    /// <summary>Completes when the process has exited.</summary>
    Task WaitForExitAsync(CancellationToken cancellationToken);

    /// <summary>Ends the process at once, with its child processes.</summary>
    void Kill();
}
