namespace Curl.Mcp.Protocol.Tools;

/// <summary>A guard that answers the text a test gives it and records what it is told.</summary>
internal sealed class RecordingToolCallGuard(string? offLineText = null) : IMcpToolCallGuard
{
    public string? OffLineText => offLineText;

    public string? Client { get; private set; }

    public int Failures { get; private set; }

    public void IdentifyClient(string client) => Client = client;

    public void RecordFailure() => Failures++;
}
