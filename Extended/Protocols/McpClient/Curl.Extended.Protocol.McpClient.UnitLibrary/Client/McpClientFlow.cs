using System.Text;
using System.Text.Json;
using Curl.Extended.Protocol.McpClient.StreamableHttp;
using Curl.Extended.Protocol.McpClient.Wire;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.McpClient.Client;

/// <summary>
/// The client side of one MCP exchange (Model Context Protocol 2025-06-18): <c>initialize</c> and
/// <c>notifications/initialized</c> ("Lifecycle &gt; Initialization"), then every page of <c>tools/list</c> or one
/// <c>tools/call</c> ("Server Features &gt; Tools"), writing what the server returns to the output.
/// </summary>
/// <param name="session">The session to the server.</param>
/// <param name="output">Where tool lines and content items go.</param>
/// <param name="cancellationToken">Cancels the exchange.</param>
internal sealed class McpClientFlow(IMcpSession session, Stream output, CancellationToken cancellationToken)
{
    /// <summary>The <c>clientInfo.name</c> curl gives in <c>initialize</c>.</summary>
    internal const string ClientName = "curl";

    /// <summary>The <c>clientInfo.version</c> curl gives in <c>initialize</c>.</summary>
    internal const string ClientVersion = "1.0.0";

    private readonly McpRequestWriter writer = new();

    /// <summary>Gets how many bytes have been written to the output.</summary>
    public long BytesWritten { get; private set; }

    /// <summary>Gets a value indicating whether the <c>tools/call</c> request has been sent, so the <c>-d</c> body has left (EXT-224).</summary>
    public bool ToolCallWasSent { get; private set; }

    /// <summary>
    /// Sends <c>initialize</c>, takes the server's protocol version for the session, and sends <c>notifications/initialized</c>.
    /// A version curl does not support ends the exchange before the notification with exit 8 ("Lifecycle &gt; Version
    /// Negotiation", ADR-1190), and so does a server that declares no tools capability, since every request curl
    /// makes is a tools request and both parties use only negotiated capabilities ("Lifecycle &gt; Capability Negotiation").
    /// </summary>
    public async Task InitializeAsync()
    {
        JsonElement result = await RequestAsync(writer.WriteInitialize(ClientName, ClientVersion)).ConfigureAwait(false);
        McpInitializeResult initializeResult = McpResponseReader.ReadInitializeResult(result);
        string protocolVersion = initializeResult.ProtocolVersion;
        if (protocolVersion != McpRequestWriter.LatestProtocolVersion)
        {
            throw new McpClientException(CurlExitCode.WeirdServerReply, $"MCP server answered unsupported protocol version {protocolVersion}");
        }

        if (!initializeResult.DeclaresTools)
        {
            throw new McpClientException(CurlExitCode.WeirdServerReply, "MCP server declares no tools capability");
        }

        session.UseProtocolVersion(protocolVersion);
        await session.SendNotificationAsync(McpRequestWriter.WriteInitializedNotification(), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Lists every tool, following <c>nextCursor</c> ("Utilities &gt; Pagination"), one line each: its name, then a tab and its
    /// description with line breaks turned into spaces when it has one. Other control characters in either are escaped
    /// (<see cref="ServerTextEscaping" />), so a tool is one line.
    /// A <c>nextCursor</c> the server already gave means the listing cannot end, so it ends with exit 8 naming the cursor.
    /// </summary>
    public async Task ListToolsAsync()
    {
        HashSet<string> cursorsSent = [];
        string? cursor = null;
        do
        {
            JsonElement result = await RequestAsync(writer.WriteListTools(cursor)).ConfigureAwait(false);
            McpToolsListResult page = McpResponseReader.ReadToolsListResult(result);
            foreach (McpTool tool in page.Tools)
            {
                await WriteLineAsync(ToolLineOf(tool)).ConfigureAwait(false);
            }

            cursor = page.NextCursor;
            if (cursor is not null && !cursorsSent.Add(cursor))
            {
                throw new McpClientException(CurlExitCode.WeirdServerReply, $"MCP server repeated the pagination cursor \"{cursor}\", so the tool listing cannot end");
            }
        }
        while (cursor is not null);
    }

    private static string ToolLineOf(McpTool tool)
    {
        string name = ServerTextEscaping.EscapeControlCharacters(tool.Name);
        return tool.Description is null ? name : name + "\t" + ServerTextEscaping.EscapeControlCharacters(tool.Description.ReplaceLineEndings(" "));
    }

    /// <summary>
    /// Calls the tool and writes each content item on its own line: a text item's text, any other item as its JSON. A result
    /// with no content items writes its <c>structuredContent</c> object, when it has one, as its JSON.
    /// </summary>
    /// <param name="call">The tool and its arguments.</param>
    /// <returns><see langword="false"/> when the result has <c>isError</c> set (a tool execution error, "Error Handling").</returns>
    public async Task<bool> CallToolAsync(McpToolCall call)
    {
        ToolCallWasSent = true;
        JsonElement response = await RequestAsync(writer.WriteCallTool(call.Name, call.ArgumentsJson)).ConfigureAwait(false);
        McpCallToolResult result = McpResponseReader.ReadCallToolResult(response);
        foreach (McpContent item in result.Content)
        {
            await WriteLineAsync(item.Text ?? item.Json).ConfigureAwait(false);
        }

        if (result.Content.Count == 0 && result.StructuredContentJson is { } structured)
        {
            await WriteLineAsync(structured).ConfigureAwait(false);
        }

        return !result.IsError;
    }

    /// <summary>
    /// Sends <paramref name="request"/>; when the server answers that the session expired (404 to a request carrying an
    /// <c>Mcp-Session-Id</c>, Streamable HTTP "Session Management"), starts a new session with <see cref="InitializeAsync"/>
    /// and sends the request once more in it.
    /// </summary>
    private async Task<JsonElement> RequestAsync(McpOutgoingRequest request)
    {
        McpResponse response;
        try
        {
            response = await session.SendRequestAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (McpHttpException exception) when (exception.Failure == McpHttpFailure.SessionExpired)
        {
            await InitializeAsync().ConfigureAwait(false);
            response = await session.SendRequestAsync(request, cancellationToken).ConfigureAwait(false);
        }

        return response.Error is { } error
            ? throw new McpClientException(CurlExitCode.WeirdServerReply, $"MCP server error {error.Code}: {error.Message}")
            : response.Result.GetValueOrDefault();
    }

    private async Task WriteLineAsync(string line)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(line + "\n");
        await output.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        BytesWritten += bytes.Length;
    }
}
