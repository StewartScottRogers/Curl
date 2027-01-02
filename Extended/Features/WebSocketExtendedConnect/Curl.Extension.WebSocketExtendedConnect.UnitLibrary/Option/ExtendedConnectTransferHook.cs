using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.WebSocketExtendedConnect.Http2;
using Curl.Extension.WebSocketExtendedConnect.Http3;
using Curl.Protocol.Abstractions;
using Curl.WebSocket;

namespace Curl.Extension.WebSocketExtendedConnect.Option;

/// <summary>
/// Opens a ws or wss transfer's WebSocket with extended CONNECT over HTTP/2 (<c>h2</c>, RFC 8441) or HTTP/3
/// (<c>h3</c>, RFC 9220, wss only) on a connection from the connector the transfer goes over (ADR-2064), and runs it with
/// <see cref="ExtendedConnectSession" />; any other transfer goes on unchanged. The request carries the options' header
/// fields and goes through the transfer's proxy; an option it cannot carry fails the transfer before anything is
/// connected (<see cref="ExtendedConnectOptionFields" />, ADR-1812).
/// </summary>
/// <param name="version">The <c>--ws-extended-connect</c> argument: <c>h2</c> or <c>h3</c>.</param>
/// <param name="randomSource">The source of each sent frame's mask.</param>
internal sealed class ExtendedConnectTransferHook(string version, IWebSocketRandomSource randomSource) : ITransferHook
{
    /// <inheritdoc />
    public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, TransferHookServices services, Func<ITransferContext, ValueTask<TransferResult>> next)
    {
        bool secure = context.Url.Scheme.Equals("wss", StringComparison.OrdinalIgnoreCase);
        if (!secure && !context.Url.Scheme.Equals("ws", StringComparison.OrdinalIgnoreCase))
        {
            return next(context);
        }

        if (ExtendedConnectOptionFields.RefusalOf(context) is { } refusal)
        {
            return ValueTask.FromResult(TransferResult.Failure(CurlExitCode.FailedInit, refusal));
        }

        return version switch
        {
            "h2" => new(OpenOverHttp2Async(context, services.TransferConnector, secure)),
            "h3" => new(OpenOverHttp3Async(context, services.TransferConnector, secure)),
            _ => ValueTask.FromResult(TransferResult.Failure(CurlExitCode.FailedInit, $"--ws-extended-connect takes h2 or h3, not \"{version}\"")),
        };
    }

    private async Task<TransferResult> OpenOverHttp2Async(ITransferContext context, IConnector connector, bool secure)
    {
        CurlUrl url = context.Url;
        ConnectResult connected = await connector.ConnectAsync(TargetOf(context, secure, "h2"), context.CancellationToken).ConfigureAwait(false);
        if (connected.Connection is not { } connection)
        {
            return TransferResult.Failure(connected.ExitCode, ServerTextEscaping.EscapeControlCharacters(connected.ErrorMessage!));
        }

        await using (connection.ConfigureAwait(false))
        {
            if (secure && connected.ApplicationProtocol != "h2")
            {
                return TransferResult.Failure(CurlExitCode.Http2, $"The server at {url.Host} did not negotiate h2 with ALPN, so it cannot take an extended CONNECT over HTTP/2");
            }

            try
            {
                Http2WebSocket webSocket = await Http2WebSocketClient.OpenAsync(
                    new ConnectionStream(connection), SchemeOf(secure), PathOf(context), ExtendedConnectOptionFields.AuthorityOf(context), [], ExtendedConnectOptionFields.Of(context), randomSource, context.CancellationToken).ConfigureAwait(false);
                return await ExtendedConnectSession.RunAsync(new Http2ExtendedConnectChannel(webSocket), context).ConfigureAwait(false);
            }
            catch (Http2WebSocketException failure)
            {
                return TransferResult.Failure(CurlExitCode.Http2, failure.Message);
            }
        }
    }

    private async Task<TransferResult> OpenOverHttp3Async(ITransferContext context, IConnector connector, bool secure)
    {
        if (Http3RefusalOf(context, secure) is { } refusal)
        {
            return refusal;
        }

        MultiplexedConnectResult connected = await connector.ConnectMultiplexedAsync(TargetOf(context, secure, "h3"), context.CancellationToken).ConfigureAwait(false);
        if (connected.Connection is not { } connection)
        {
            return TransferResult.Failure(connected.ExitCode, ServerTextEscaping.EscapeControlCharacters(connected.ErrorMessage!));
        }

        try
        {
            Http3ExtendedConnectWebSocket webSocket = await Http3ExtendedConnectClient.OpenAsync(
                connection, SchemeOf(secure), PathOf(context), ExtendedConnectOptionFields.AuthorityOf(context), [], ExtendedConnectOptionFields.Of(context), randomSource, context.CancellationToken).ConfigureAwait(false);
            return await RunAndDisposeAsync(webSocket, context).ConfigureAwait(false);
        }
        catch (Http3ExtendedConnectException failure)
        {
            return TransferResult.Failure(CurlExitCode.Http3, failure.Message);
        }
    }

    // Why h3 cannot open the WebSocket, before anything is connected. QUIC runs over UDP, which no Unix domain socket
    // carries, so --unix-socket is refused as for https over HTTP/3 (BL-7732).
    private static TransferResult? Http3RefusalOf(ITransferContext context, bool secure)
    {
        if (!secure)
        {
            return TransferResult.Failure(CurlExitCode.UnsupportedProtocol, "--ws-extended-connect h3 needs a wss:// URL: HTTP/3 always runs over TLS");
        }

        return context.Http is { OverUnixSocket: true }
            ? TransferResult.Failure(CurlExitCode.QuicConnectError, "HTTP/3 cannot be used over UNIX domain sockets")
            : Http3ProxyRefusalOf(context);
    }

    // The connector takes no SOCKS proxy for QUIC and would connect directly, so one is refused here (ADR-1812).
    private static TransferResult? Http3ProxyRefusalOf(ITransferContext context) =>
        context.Proxy is { Kind: not (ProxyKind.Http or ProxyKind.Http10 or ProxyKind.Https) }
            ? TransferResult.Failure(CurlExitCode.Proxy, "--ws-extended-connect h3 cannot go through a SOCKS proxy: HTTP/3 reaches its server through an HTTP or HTTPS proxy only")
            : null;

    private static async Task<TransferResult> RunAndDisposeAsync(Http3ExtendedConnectWebSocket webSocket, ITransferContext context)
    {
        await using (webSocket.ConfigureAwait(false))
        {
            return await ExtendedConnectSession.RunAsync(new Http3ExtendedConnectChannel(webSocket), context).ConfigureAwait(false);
        }
    }

    // A secure h2 target carries PoolScheme https, the one scheme whose TLS handshake offers the target's
    // ApplicationProtocols through ALPN, so the ClientHello offers h2 (ADR-1197 precedent, BL-6716); it is never pooled.
    private static ConnectTarget TargetOf(ITransferContext context, bool secure, string applicationProtocol) =>
        new(context.Url.Host, context.Url.Port, secure)
        {
            ApplicationProtocols = [applicationProtocol],
            PoolScheme = secure && applicationProtocol == "h2" ? "https" : null,
            IsNeverPooled = secure && applicationProtocol == "h2",
            Proxy = context.Proxy,
            SpeaksHttp = true,
            Events = context.Events,
            DiagnosticLog = context.DiagnosticLog,
        };

    private static string SchemeOf(bool secure) => secure ? "https" : "http";

    private static string PathOf(ITransferContext context) =>
        context.Http?.RequestTarget ?? (context.Url.Query is { } query ? $"{context.Url.AbsolutePath}?{query}" : context.Url.AbsolutePath);
}
