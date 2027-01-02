namespace Curl.Mcp.Protocol.Server;

/// <summary>A handler that wants to know which client initialized the server.</summary>
public interface IMcpClientListener
{
    /// <summary>Called when a client sends <c>initialize</c> with a <c>clientInfo</c>.</summary>
    /// <param name="client">The client's name and version, separated by a space; either may be empty.</param>
    void IdentifyClient(string client);
}
