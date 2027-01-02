using Curl.Extended.Protocol.McpClient.Stdio;
using Curl.Extended.Protocol.McpClient.StreamableHttp;
using Curl.Extended.Protocol.McpClient.Wire;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.McpClient.Client;

/// <summary>
/// Serves <c>mcp://host[:port]/endpoint</c> and <c>mcps://</c> over Streamable HTTP and <c>mcp+stdio://localhost/command?args</c>
/// over stdio (ADR-1074): without a body it lists the server's tools, with a <c>-d</c> body (<see cref="McpToolCall"/>) it
/// calls one. The exchange itself is <see cref="McpClientFlow"/>.
/// </summary>
/// <param name="connector">Opens the connection to an HTTP endpoint.</param>
/// <param name="processStarter">Starts a local server.</param>
/// <param name="redirectedStandardError">Gives where <c>--stderr</c> sends a local server's standard error, or <see langword="null"/> to leave it on the process's own (<see cref="ProtocolHandlerServices.RedirectedStandardError"/>).</param>
internal sealed class McpProtocolHandler(IConnector connector, IMcpServerProcessStarter processStarter, Func<Stream?>? redirectedStandardError = null) : IProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.Header | RequestOptions.Credentials | RequestOptions.BearerToken;

    /// <summary>The scheme of the local-process form.</summary>
    internal const string StdioScheme = "mcp+stdio";

    /// <summary>The error text for a <c>-d</c> body that is not a tool call.</summary>
    internal const string NotAToolCall = "MCP: the data must be a JSON object with a string \"name\" and an optional object \"arguments\"";

    /// <summary>The error text for an <c>mcp+stdio</c> URL that names no local program.</summary>
    internal const string NoLocalCommand = "MCP: an mcp+stdio URL names a local program: mcp+stdio://localhost/command?arg1&arg2";

    /// <summary>The error text when the tool reports a tool execution error.</summary>
    internal const string ToolReportedError = "MCP: the tool reported an error";

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = ["mcp", McpHttpSession.SecureScheme, StdioScheme];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if ((RefusalUnderSslRequired(context) ?? PartialTransferRefusal(context)) is { } refusal)
        {
            return refusal;
        }

        McpToolCall? call = context.PostData is { } body ? McpToolCall.From(body) : null;
        if (context.PostData is not null && call is null)
        {
            return TransferResult.Failure(CurlExitCode.FailedInit, NotAToolCall);
        }

        return await WholeResultTransfer.RunAsync(context, output => RunSessionAsync(context, call, output)).ConfigureAwait(false);
    }

    private async ValueTask<TransferResult> RunSessionAsync(ITransferContext context, McpToolCall? call, Stream output)
    {
        IMcpSession session;
        try
        {
            session = OpenSession(context);
        }
        catch (McpClientException failure)
        {
            return TransferResult.Failure(failure.ExitCode, failure.Message);
        }

        context.Progress.ReportTransferStarted();
        await using (session.ConfigureAwait(false))
        {
            var flow = new McpClientFlow(session, output, context.CancellationToken);
            return await TransferAsync(flow, session, call, context.PostData?.Length ?? 0, context.CancellationToken).ConfigureAwait(false);
        }
    }

    // mcp+stdio:// runs a local program and opens no connection, so there is nothing for TLS to protect.
    private static TransferResult? RefusalUnderSslRequired(ITransferContext context) =>
        string.Equals(context.Url.Scheme, StdioScheme, StringComparison.OrdinalIgnoreCase)
            ? null
            : SslRequiredRefusal.RefusalOf(context, McpHttpSession.SecureScheme);

    // MCP has no way to ask for part of a result, so -r and -C are refused rather than ignored: a resumed download
    // would append the whole result to the partial file (EXT-293). A resume from offset 0 asks for all of it.
    private static TransferResult? PartialTransferRefusal(ITransferContext context)
    {
        bool ranged = context.RangeText is not null || context.Range is not null;
        if (!ranged && !context.ResumeUploadFromUnknownOffset && context.ResumeFrom.GetValueOrDefault() == 0)
        {
            return null;
        }

        string option = ranged ? "-r/--range" : "-C/--continue-at";
        return TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// does not support {option}; it transfers only whole results");
    }

    // A tool call the server received and then refused still sent its body: %{size_upload} counts it (EXT-224, BL-6905).
    private static TransferReport UploadReportOf(McpClientFlow flow, long bodyLength) =>
        new() { UploadSize = flow.ToolCallWasSent ? bodyLength : 0 };

    // A refused status goes in the report, so --retry sees a 503 and its Retry-After (EXT-327).
    private static TransferReport WithRefusal(TransferReport report, Exception failure) =>
        failure is McpHttpException { StatusCode: { } status } refused
            ? report with { AnsweredOverHttp = true, ResponseCode = status, ResponseHeaders = refused.ResponseHeaders }
            : report;

    /// <summary>Gives the exit code an exception from the exchange ends the transfer with, or <see langword="null"/> for one it does not handle.</summary>
    internal static CurlExitCode? ExitCodeOf(Exception exception) => exception switch
    {
        McpClientException failure => failure.ExitCode,
        McpHttpException http => ExitCodeOfHttp(http),
        McpWireFormatException or McpServerExitedException => CurlExitCode.WeirdServerReply,
        _ => null,
    };

    /// <summary>Gives exit 67 for a 401 the credentials did not clear (MCP 2025-06-18 "Authorization", ADR-1243), else exit 8.</summary>
    private static CurlExitCode ExitCodeOfHttp(McpHttpException exception) =>
        exception.StatusCode == 401 ? CurlExitCode.LoginDenied : CurlExitCode.WeirdServerReply;

    private static async Task<TransferResult> TransferAsync(McpClientFlow flow, IMcpSession session, McpToolCall? call, long bodyLength, CancellationToken cancellationToken)
    {
        try
        {
            await flow.InitializeAsync().ConfigureAwait(false);
            bool succeeded = true;
            if (call is null)
            {
                await flow.ListToolsAsync().ConfigureAwait(false);
            }
            else
            {
                succeeded = await flow.CallToolAsync(call).ConfigureAwait(false);
            }

            await session.EndAsync(cancellationToken).ConfigureAwait(false);
            return succeeded
                ? TransferResult.Success(flow.BytesWritten)
                : new TransferResult(CurlExitCode.HttpReturnedError, flow.BytesWritten, ToolReportedError) { Report = UploadReportOf(flow, bodyLength) with { DownloadSize = flow.BytesWritten } };
        }
        catch (Exception failure) when (ExitCodeOf(failure) is { } exitCode)
        {
            return new TransferResult(exitCode, flow.BytesWritten, ServerTextEscaping.EscapeControlCharacters(failure.Message)) { Report = WithRefusal(UploadReportOf(flow, bodyLength) with { DownloadSize = flow.BytesWritten }, failure) };
        }
    }

    private IMcpSession OpenSession(ITransferContext context)
    {
        if (!string.Equals(context.Url.Scheme, StdioScheme, StringComparison.OrdinalIgnoreCase))
        {
            return new McpHttpSession(connector, context);
        }

        McpStdioCommand command = McpStdioCommand.From(context.Url)
            ?? throw new McpClientException(CurlExitCode.UrlMalformat, NoLocalCommand);
        return McpStdioClientSession.Start(processStarter, command, context.TimeProvider, context.MaxTime, context.OperationStarted, redirectedStandardError?.Invoke());
    }
}
