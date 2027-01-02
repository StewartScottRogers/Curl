using System.Runtime.CompilerServices;
using Curl.Extended.Protocol.SignalR.Transport;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;
using Curl.WebSocket;

namespace Curl.Extended.Protocol.SignalR.Client;

/// <summary>
/// Serves <c>signalr://host[:port]/hub[?query]</c> and its TLS form <c>signalrs://</c> (ADR-1084): negotiates with the
/// hub at <c>http://</c> (or <c>https://</c>) the same host, port, path and query (TransportProtocols.md), opens the
/// WebSocket transport it offers and runs <see cref="SignalRHubSession"/> with the <c>-d</c> call.
/// </summary>
/// <param name="connector">Opens each connection, with TLS for <c>https</c> and <c>wss</c>.</param>
/// <param name="randomSource">The source of the <c>Sec-WebSocket-Key</c> and each frame's mask.</param>
/// <param name="timeProvider">The clock of the keep-alive Ping; the system clock when <see langword="null"/>.</param>
public sealed class SignalRProtocolHandler(IConnector connector, IWebSocketRandomSource randomSource, TimeProvider? timeProvider = null) : IProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Header | RequestOptions.Cookie | RequestOptions.Credentials | RequestOptions.BearerToken;

    private const string SecureScheme = "signalrs";

    private const string ConnectionReset = "Recv failure: Connection was reset";

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = ["signalr", SecureScheme];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (SslRequiredRefusal.RefusalOf(context, SecureScheme) is { } refusal)
        {
            return refusal;
        }

        var callBytesSent = new StrongBox<long>();
        try
        {
            return await WholeResultTransfer.RunAsync(context, async output => TransferResult.Success(await TransferAsync(context, callBytesSent, output).ConfigureAwait(false))).ConfigureAwait(false);
        }
        catch (SignalRConnectException failure)
        {
            return new TransferResult(failure.Result.ExitCode, 0, failure.Result.ErrorMessage) { IsConnectionRefused = failure.Result.IsConnectionRefused };
        }
        catch (SignalRHubException failure)
        {
            return FailureAfterCall(failure.ExitCode, failure.Message, callBytesSent);
        }
        catch (SignalRTransportException failure)
        {
            return WithRefusal(FailureAfterCall(failure.ExitCode, $"SignalR: {failure.Message}", callBytesSent), failure.RefusedResponse);
        }
        catch (SignalRWireFormatException failure)
        {
            return FailureAfterCall(CurlExitCode.WeirdServerReply, $"SignalR: {failure.Message}", callBytesSent);
        }
        catch (IOException)
        {
            return FailureAfterCall(CurlExitCode.RecvError, ConnectionReset, callBytesSent);
        }
    }

    // A refused status goes in the report, so --retry sees a 503 and its Retry-After (EXT-327).
    private static TransferResult WithRefusal(TransferResult result, HttpResponseHead? refused) =>
        refused is null
            ? result
            : result with { Report = result.Report! with { AnsweredOverHttp = true, ResponseCode = refused.StatusCode, ResponseHeaders = [.. refused.Headers] } };

    // A call the hub received and then failed still sent its body: %{size_upload} counts those bytes (EXT-224, as EXT-198 did for the brokers).
    private static TransferResult FailureAfterCall(CurlExitCode exitCode, string message, StrongBox<long> callBytesSent) =>
        TransferResult.Failure(exitCode, ServerTextEscaping.EscapeControlCharacters(message)) with { Report = new TransferReport { UploadSize = callBytesSent.Value } };

    /// <summary>
    /// Gives the hub's endpoint URL for <paramref name="url"/>: <c>http</c> for <c>signalr</c> and <c>https</c> for
    /// <c>signalrs</c>, port 80 or 443 unless the URL names one, with the URL's path and query.
    /// </summary>
    internal static Uri EndpointUrlOf(CurlUrl url)
    {
        bool isSecure = string.Equals(url.Scheme, SecureScheme, StringComparison.OrdinalIgnoreCase);
        int port = url.Port >= 0 ? url.Port : isSecure ? 443 : 80;
        var builder = new UriBuilder(isSecure ? Uri.UriSchemeHttps : Uri.UriSchemeHttp, url.IdnHost, port, url.RequestPath);
        if (url.Query is { } query)
        {
            builder.Query = query;
        }

        return builder.Uri;
    }

    /// <summary>Gives the call's body: <c>-d</c>'s data, else <c>-T</c>'s upload read whole, else none (listen).</summary>
    internal static async ValueTask<ReadOnlyMemory<byte>?> CallBodyAsync(ITransferContext context)
    {
        if (context.PostData is not null || context.Upload is not { } upload)
        {
            return context.PostData;
        }

        using var body = new MemoryStream();
        await upload.CopyToAsync(body, context.CancellationToken).ConfigureAwait(false);
        return body.ToArray();
    }

    private async Task<long> TransferAsync(ITransferContext context, StrongBox<long> callBytesSent, Stream output)
    {
        ReadOnlyMemory<byte>? body = await CallBodyAsync(context).ConfigureAwait(false);
        byte[]? callRecord = SignalRCall.RecordFor(body);
        IReadOnlyList<KeyValuePair<string, string>> requestFields = HandshakeHeaderFields.Of(context);
        var negotiator = new SignalRNegotiator(async (url, cancellationToken) =>
        {
            IConnection negotiation = await OpenAsync(url, context, cancellationToken).ConfigureAwait(false);

            // Past connect: curl sends the negotiate POST as the transfer's request, so -m during it is "Operation timed out".
            context.Progress.ReportTransferStarted();
            return negotiation;
        }, requestFields, context.Http?.SendsCredentialsToOtherOrigins ?? false,
            (url, fields) => FurtherRequestFields.SignedFor(context, "POST", url, fields),
            context.Http);
        NegotiatedWebSocketEndpoint endpoint = await negotiator.NegotiateAsync(EndpointUrlOf(context.Url), context.CancellationToken);
        await using IConnection connection = await OpenAsync(endpoint.WebSocketUrl, context, context.CancellationToken);
        // The negotiator was given fields, so the endpoint it answers has them.
        IReadOnlyList<KeyValuePair<string, string>> upgradeFields = FurtherRequestFields.SignedFor(context, "GET", endpoint.WebSocketUrl, endpoint.RequestFields!);
        SignalRWebSocketSession session = await SignalRWebSocketUpgrade.UpgradeAsync(
            connection, endpoint.WebSocketUrl, endpoint.AccessToken, randomSource, context.CancellationToken, upgradeFields);
        context.Progress.ReportTransferStarted();
        var hub = new SignalRHubSession(session, callRecord, output, context.Progress, timeProvider ?? TimeProvider.System);
        try
        {
            return await hub.RunAsync(context.CancellationToken);
        }
        finally
        {
            callBytesSent.Value = hub.CallWasSent ? body.GetValueOrDefault().Length : 0;
        }
    }

    private async ValueTask<IConnection> OpenAsync(Uri url, ITransferContext context, CancellationToken cancellationToken)
    {
        var target = new ConnectTarget(url.IdnHost, url.Port, url.Scheme is "https" or "wss")
        {
            Proxy = context.Proxy,
            Events = context.Events,
            DiagnosticLog = context.DiagnosticLog,
        };
        // A negotiate redirect may leave TLS, which --ssl-reqd refuses before the connection is opened (ADR-1752, EXT-360).
        ConnectResult result = await new SslRequiredConnector(connector, context).ConnectAsync(target, cancellationToken).ConfigureAwait(false);
        return result.Connection ?? throw new SignalRConnectException(result);
    }
}
