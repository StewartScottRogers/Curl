using System.Text.Json;
using Curl.Mcp.Protocol.Model;

namespace Curl.Mcp.Tools;

/// <summary>
/// The <c>transfer</c> tool on the hand-written server abstractions: the same name, description, input schema and
/// results as the SDK-attributed tool it replaced (BL-3388), reading its <c>arguments</c> itself. A wrong argument shape is refused
/// first with <see cref="McpTransferRequestCheck.CheckArgumentShapes" />, as the SDK's call-tool filter refused it
/// (ADR-0771); an omitted or <c>null</c> field takes the default the SDK method's signature gave it.
/// </summary>
/// <param name="tool">Runs the transfer the arguments describe.</param>
public sealed class TransferMcpTool(McpTransferTool tool) : IMcpTool
{
    /// <inheritdoc />
    public string Name => "transfer";

    /// <inheritdoc />
    public string Description =>
        "Makes one request, described by fields rather than a command line, through Curl's transfer engine, and returns a structured result: "
        + "the status code, the response headers, the body (text, or base64 when it is not UTF-8) and timing and size information. "
        + "Prefer it to the `curl` tool for a single HTTP request whose response you want to read; use `curl` for anything else, "
        + "such as files, other protocols or any curl option this tool has no field for. Its minTlsVersion and caFile fields set the lowest TLS version and a CA file (inside CURL_MCP_ROOT) for a self-signed server; proxyUser, proxyCaFile and resolve set a proxy login, a proxy CA file and host pins. The body returned is limited to the server's limit, 1 MiB (1048576 bytes) unless CURL_MCP_MAX_RESPONSE_BYTES sets another, and is cut with isTruncated true past it; maxBodyBytes changes the limit for one call, up to a ceiling of 64 MiB (67108864 bytes); a larger value is refused, and when CURL_MCP_MAX_RESPONSE_BYTES is set below that, a value above the variable's value is cut to it. A URL of one of Curl's extended protocols (the version tool's extendedProtocols) runs through its extension, as curl's own schemes run through theirs. A failed transfer is a tool error carrying "
        + "libcurl's error code.";

    /// <inheritdoc />
    public string InputSchemaJson => """
        {
          "type": "object",
          "properties": {
            "url": { "description": "The absolute URL to transfer, e.g. https://example.com/; file: URLs are refused.", "type": "string" },
            "method": { "description": "The request method, sent as given; GET when omitted. For an rtsp:// URL it names the RTSP request instead, set as CURLOPT_RTSP_REQUEST with the URL as the stream URI: OPTIONS (also GET, the default), DESCRIBE, ANNOUNCE, SETUP (with a Transport header), GET_PARAMETER or SET_PARAMETER; PLAY, PAUSE, TEARDOWN and RECORD need a session ID a single call cannot carry, and any other method is refused with a tool error, nothing sent.", "type": "string", "default": "GET" },
            "headers": {
              "description": "Extra request headers, in the order sent. An empty value removes the header, including a default one such as Accept, as curl -H 'Accept:' does; an empty value with sendEmpty true sends the header empty, as curl -H 'Accept;' does.",
              "type": ["array", "null"],
              "items": {
                "type": ["object", "null"],
                "properties": { "name": { "type": ["string", "null"] }, "value": { "type": ["string", "null"] }, "sendEmpty": { "type": "boolean", "default": false } },
                "required": ["name", "value"]
              },
              "default": null
            },
            "body": {
              "description": "The request body: inline text sent as UTF-8, or base64 when isBase64 is true. Never a file.",
              "type": ["object", "null"],
              "properties": { "content": { "type": ["string", "null"] }, "isBase64": { "type": "boolean" } },
              "required": ["content", "isBase64"],
              "default": null
            },
            "followRedirects": { "description": "Whether redirects are followed, as curl -L follows them.", "type": "boolean", "default": false },
            "timeoutSeconds": { "description": "The longest the whole transfer may take, in seconds; omit or 0 for no limit.", "type": ["number", "null"], "default": null },
            "insecure": { "description": "Whether the server's certificate goes unverified, as curl -k leaves it.", "type": "boolean", "default": false },
            "proxy": { "description": "The proxy to use, as curl -x takes it; the environment's when omitted.", "type": ["string", "null"], "default": null },
            "userAgent": { "description": "The User-Agent header; none is sent when omitted.", "type": ["string", "null"], "default": null },
            "minTlsVersion": { "description": "The lowest TLS version to accept, as curl --tlsv1.2 sets it: 1.0, 1.1, 1.2 or 1.3; the default when omitted.", "type": ["string", "null"], "enum": ["1.0", "1.1", "1.2", "1.3", null], "default": null },
            "caFile": { "description": "A CA certificate file to verify the server with, as curl --cacert takes it, e.g. for a self-signed server; it must lie inside CURL_MCP_ROOT, else the call is refused with PathRefused.", "type": ["string", "null"], "default": null },
            "proxyUser": { "description": "The proxy login as user:password, as curl --proxy-user takes it; never logged or traced.", "type": ["string", "null"], "default": null },
            "proxyCaFile": { "description": "A CA certificate file to verify an HTTPS proxy with, as curl --proxy-cacert takes it; it must lie inside CURL_MCP_ROOT, else the call is refused with PathRefused.", "type": ["string", "null"], "default": null },
            "resolve": { "description": "Host pins, each host:port:address as curl --resolve takes it.", "type": ["array", "null"], "items": { "type": "string" }, "default": null },
            "maxBodyBytes": { "description": "The most response body bytes returned, 1 to 67108864 (64 MiB); the default is the server's limit, 1048576 (1 MiB) unless CURL_MCP_MAX_RESPONSE_BYTES sets another; a larger value is refused; when that variable is set below 64 MiB, a value above it is cut to it. A longer body is cut with isTruncated true.", "type": ["integer", "null"], "default": null }
          },
          "required": ["url"]
        }
        """;

    /// <inheritdoc />
    public McpToolAnnotations? Annotations => null;

    /// <inheritdoc />
    public async ValueTask<McpToolCallResult> CallAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        Dictionary<string, JsonElement> fields = ReadFields(arguments);
        McpTransferToolResult result = McpTransferRequestCheck.CheckArgumentShapes(fields) is McpToolFailure failure
            ? McpTransferToolResult.Failed(failure)
            : await tool.RunAsync(ReadRequest(fields), cancellationToken).ConfigureAwait(false);
        return new McpToolCallResult(
            [new McpTextContent(JsonSerializer.Serialize(result, TransferMcpToolJson.Default.McpTransferToolResult))],
            result.IsError);
    }

    private static Dictionary<string, JsonElement> ReadFields(JsonElement arguments)
    {
        Dictionary<string, JsonElement> fields = new(StringComparer.Ordinal);
        if (arguments.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in arguments.EnumerateObject())
            {
                fields[property.Name] = property.Value;
            }
        }

        return fields;
    }

    private static McpTransferRequest ReadRequest(Dictionary<string, JsonElement> fields) =>
        new(Text(fields, "url") ?? string.Empty)
        {
            Method = Text(fields, "method") ?? "GET",
            Headers = Headers(fields),
            Body = Body(fields),
            FollowRedirects = Flag(fields, "followRedirects"),
            TimeoutSeconds = Number(fields, "timeoutSeconds"),
            Insecure = Flag(fields, "insecure"),
            Proxy = Text(fields, "proxy"),
            UserAgent = Text(fields, "userAgent"),
            MinTlsVersion = Text(fields, "minTlsVersion"),
            CaFile = Text(fields, "caFile"),
            ProxyUser = Text(fields, "proxyUser"),
            ProxyCaFile = Text(fields, "proxyCaFile"),
            Resolve = Field(fields, "resolve") is JsonElement resolve ? [.. resolve.EnumerateArray().Select(item => item.GetString()!)] : [],
            MaxBodyBytes = Field(fields, "maxBodyBytes") is JsonElement maxBodyBytes ? maxBodyBytes.GetInt32() : null,
        };

    private static string? Text(Dictionary<string, JsonElement> fields, string name) =>
        Field(fields, name) is JsonElement value ? value.GetString() : null;

    private static bool Flag(Dictionary<string, JsonElement> fields, string name) =>
        Field(fields, name) is JsonElement value && value.GetBoolean();

    private static double? Number(Dictionary<string, JsonElement> fields, string name) =>
        Field(fields, name) is JsonElement value ? value.GetDouble() : null;

    private static McpTransferHeader[] Headers(Dictionary<string, JsonElement> fields) =>
        Field(fields, "headers") is JsonElement value ? value.Deserialize(TransferMcpToolJson.Default.McpTransferHeaderArray)! : [];

    private static McpTransferBody? Body(Dictionary<string, JsonElement> fields) =>
        Field(fields, "body") is JsonElement value ? value.Deserialize(TransferMcpToolJson.Default.McpTransferBody) : null;

    private static JsonElement? Field(Dictionary<string, JsonElement> fields, string name) =>
        fields.TryGetValue(name, out JsonElement value) && value.ValueKind != JsonValueKind.Null ? value : null;
}
