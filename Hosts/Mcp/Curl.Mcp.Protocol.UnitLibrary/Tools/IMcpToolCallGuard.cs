namespace Curl.Mcp.Protocol.Tools;

/// <summary>Says whether tools may be called at all, and is told of every call that crashed or ran past its time limit.</summary>
public interface IMcpToolCallGuard
{
    /// <summary>Gets the text <c>tools/call</c> answers with while the tools are off line, or <see langword="null" /> while they may be called.</summary>
    string? OffLineText { get; }

    /// <summary>Takes note of the client that initialized the server.</summary>
    /// <param name="client">The client's name and version.</param>
    void IdentifyClient(string client);

    /// <summary>Counts one tool call that threw or ran past its time limit.</summary>
    void RecordFailure();
}
