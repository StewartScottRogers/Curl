using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Extended.Protocol.Coap.Blockwise;
using Curl.Extended.Protocol.Coap.Observe;
using Curl.Extended.Protocol.Coap.Secure;
using Curl.Extended.Protocol.Coap.Wire;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Coap.Client;

/// <summary>
/// Serves <c>coap://host[:port]/path[?query]</c> (ADR-1047): sends one confirmable request over UDP,
/// GET, or POST, PUT or DELETE as <c>-X</c>, <c>-d</c> and <c>-T</c> choose, with the <c>-d</c> data or the <c>-T</c>
/// file as its payload, block-wise when either needs more than one block (RFC 7959), and writes the whole response payload.
/// A block-wise upload the server ends before its last block is exit 55, never a success (ADR-1816), and a block-wise
/// download whose later answer carries no Block2 is exit 56 (ADR-1870). A 4.xx or 5.xx response ends with exit 0 as an HTTP error status
/// does, or with exit 22 under <c>-f</c> or <c>--fail-with-body</c>. <c>-i</c> writes the response code
/// as a header line before the payload, and <c>-v</c> reports it. Under <c>--coap-observe</c> the request
/// registers an observation and the handler writes each notification (RFC 7641, ADR-1064).
/// <c>coaps://</c> runs the same requests over DTLS 1.2 to port 5684 (RFC 7252 section 9.1, ADR-1042), connecting within <c>--connect-timeout</c> (ADR-2055). Through an HTTP
/// or HTTPS proxy (<c>-x</c>, <c>ALL_PROXY</c>) the datagrams go in a CONNECT-UDP tunnel (RFC 9298, BL-6468), through a
/// SOCKS5 proxy through its UDP relay (RFC 1928 section 7, BL-6469); through a SOCKS4 proxy without <c>--masque</c> the
/// transfer is refused with exit 97 and sends nothing (ADR-1546). Credentials, which CoAP has no field for, are refused with exit 4 (ADR-2056).
/// </summary>
/// <param name="connector">Opens the datagram channel to the server.</param>
/// <param name="randomBytes">Gives the given number of random bytes, for the Message ID, the token and the timeout's random factor.</param>
/// <param name="tlsProvider">Verifies a <c>coaps://</c> server's certificate chain under curl's trust settings.</param>
/// <param name="tunnelConnector">
/// curl's connector, which opens the CONNECT-UDP tunnel through an HTTP or HTTPS proxy and the UDP relay through a SOCKS5 one; <see langword="null" /> for none,
/// and every proxied transfer is then refused.
/// </param>
internal sealed class CoapProtocolHandler(IDatagramConnector connector, Func<int, byte[]> randomBytes, ITlsProvider tlsProvider, IConnector? tunnelConnector = null) : IProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Method | RequestOptions.Credentials | RequestOptions.BearerToken;

    /// <summary>ACK_TIMEOUT (RFC 7252 section 4.8).</summary>
    public static readonly TimeSpan AcknowledgementTimeout = TimeSpan.FromSeconds(2);

    private const int TokenLength = 4;

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = ["coap", CoapRequest.SecureScheme];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if ((SslRequiredRefusal.RefusalOf(context, CoapRequest.SecureScheme) ?? CredentialRefusal(context)) is { } refusal)
        {
            return refusal;
        }

        try
        {
            return await WholeResultTransfer.RunAsync(context, output => TransferAsync(context, output)).ConfigureAwait(false);
        }
        catch (CoapException failure)
        {
            return TransferResult.Failure(failure.ExitCode, failure.Message);
        }
    }

    /// <summary>
    /// Gives the first retransmission timeout: ACK_TIMEOUT times a factor from 1 to ACK_RANDOM_FACTOR
    /// (1.5) that a random byte picks, so 2 to 3 seconds (RFC 7252 section 4.2).
    /// </summary>
    /// <param name="random">The random byte.</param>
    /// <returns>The timeout.</returns>
    internal static TimeSpan InitialTimeoutOf(byte random) =>
        AcknowledgementTimeout + (AcknowledgementTimeout / 2 * random / byte.MaxValue);

    /// <summary>
    /// Gives the failure for a transfer that carries credentials: CoAP has no user name, password or bearer token, so
    /// leaving them out would let the user believe the request was authenticated (EXT-351, ADR-2056).
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <returns>Exit 4 naming where the credentials come from, or <see langword="null" />.</returns>
    private static TransferResult? CredentialRefusal(ITransferContext context)
    {
        if (context.Credentials is not null)
        {
            return TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// does not support -u/--user, nor credentials from a netrc file or the URL: CoAP has no user name or password");
        }

        return context.Http?.BearerToken is null
            ? null
            : TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{context.Url.Scheme}:// does not support --oauth2-bearer: CoAP has no field for a token");
    }

    /// <summary>
    /// Gives the failure for a transfer whose proxy the datagram connector would bypass: a proxy is selected
    /// (<c>-x</c>, <c>ALL_PROXY</c>) and the routed connector does not reach targets through one (a SOCKS4 proxy without
    /// <c>--masque</c>), so the request would go straight to the server (EXT-153, ADR-1546). Otherwise <see langword="null" />.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <param name="routed">The connector the transfer's channel would open through.</param>
    /// <returns>Exit 97 naming the scheme and the proxy, or <see langword="null" />.</returns>
    private static TransferResult? ProxyRefusal(ITransferContext context, IDatagramConnector routed) =>
        context.Proxy is { } proxy && routed is not IProxyDatagramConnector
            ? TransferResult.Failure(CurlExitCode.Proxy, $"{context.Url.Scheme}:// cannot go through the proxy {proxy.Host}:{proxy.Port}: CoAP runs over UDP, which reaches a proxy only through an HTTP proxy's CONNECT-UDP, a SOCKS5 proxy's UDP ASSOCIATE or --masque; give an HTTP or SOCKS5 proxy, --masque, or --noproxy to connect directly")
            : null;

    private async ValueTask<TransferResult> TransferAsync(ITransferContext context, Stream output)
    {
        IDatagramConnector routed = ProxyDatagramRoute.ConnectorFor(context, connector, tunnelConnector);
        if (ProxyRefusal(context, routed) is { } refusal)
        {
            return refusal;
        }

        CoapMessage request = await RequestOfAsync(context).ConfigureAwait(false);
        using var connectLimit = new CoapConnectLimit(context);
        int port = CoapRequest.PortOf(context.Url);
        DatagramOpenResult open = await connectLimit.RunAsync(stop => routed.OpenAsync(context.Url.IdnHost, port, stop)).ConfigureAwait(false);
        var walk = new DatagramAddressWalk(open.Resolution);
        SocketException? firstRefusal = null;
        while (true)
        {
            try
            {
                return await ExchangeOverOpenedAsync(context, connectLimit, open, walk, request, output).ConfigureAwait(false);
            }
            catch (SocketException refused) when (DatagramAddressWalk.IsPortUnreachable(refused))
            {
                firstRefusal ??= refused;
                open = await connectLimit.RunAsync(stop => OpenNextAddressAsync(routed, walk, port, stop)).ConfigureAwait(false) is { Channel: not null } reopened
                    ? reopened
                    : throw firstRefusal;
            }
        }
    }

    /// <summary>
    /// Opens the channel to the next resolved address that has not refused the request, by its address literal (the
    /// connector's resolution already applied <c>-4</c>, <c>-6</c> and <c>--resolve</c>), or gives <see langword="null" /> when none is left.
    /// </summary>
    private static async ValueTask<DatagramOpenResult?> OpenNextAddressAsync(IDatagramConnector routed, DatagramAddressWalk walk, int port, CancellationToken cancellationToken) =>
        walk.Next() is { } next ? await routed.OpenAsync(next.ToString(), port, cancellationToken).ConfigureAwait(false) : null;

    /// <summary>Runs the transfer over the channel <paramref name="open" /> gives, or fails with its exit code; a refused channel is recorded in <paramref name="walk" /> and the refusal rethrown.</summary>
    private async ValueTask<TransferResult> ExchangeOverOpenedAsync(ITransferContext context, CoapConnectLimit connectLimit, DatagramOpenResult open, DatagramAddressWalk walk, CoapMessage request, Stream output)
    {
        if (open.Channel is not { } transport)
        {
            return new TransferResult(open.ExitCode, 0, open.ErrorMessage);
        }

        await using (transport.ConfigureAwait(false))
        {
            if (ConnectFailure(transport) is { } refused)
            {
                return refused;
            }

            ReportConnectionOpened(context, transport, open.ConnectionNumber);

            try
            {
                return CoapRequest.IsSecure(context.Url)
                    ? await SecureExchangeAsync(context, connectLimit, transport, request, output).ConfigureAwait(false)
                    : await ExchangeAsync(context, transport, request, output).ConfigureAwait(false);
            }
            catch (SocketException)
            {
                walk.Refused(transport.ServerEndPoint);
                throw;
            }
        }
    }

    /// <summary>Connects the channel's socket to the server; a socket error ends with exit 55, as the send path does, before any connection is reported opened.</summary>
    private static TransferResult? ConnectFailure(IDatagramChannel transport)
    {
        try
        {
            transport.ConnectToServer();
            return null;
        }
        catch (SocketException exception) when (exception.GetType() == typeof(SocketException))
        {
            return TransferResult.Failure(CurlExitCode.SendError, $"CoAP connect failed: {exception.Message}");
        }
    }

    /// <summary>
    /// Reports the opened UDP channel, which <c>-v</c> writes as the <c>Established connection</c> line every
    /// transfer writes (ADR-1222), naming the URL's host, the server's address and the local address.
    /// </summary>
    private static void ReportConnectionOpened(ITransferContext context, IDatagramChannel transport, long connectionNumber)
    {
        if (transport.ServerEndPoint is IPEndPoint server)
        {
            context.Events.ReportConnectionOpened(new ConnectionOpenedEvent
            {
                HostName = context.Url.IdnHost,
                RemoteEndPoint = server,
                LocalEndPoint = transport.LocalEndPoint as IPEndPoint ?? new IPEndPoint(IPAddress.Any, 0),
                ConnectionNumber = connectionNumber,
            });
        }
    }

    /// <summary>Runs the DTLS 1.2 handshake over <paramref name="transport" /> and the exchange over the secured channel (RFC 7252 section 9.1).</summary>
    private async ValueTask<TransferResult> SecureExchangeAsync(ITransferContext context, CoapConnectLimit connectLimit, IDatagramChannel transport, CoapMessage request, Stream output)
    {
        DtlsDatagramChannel secured = await connectLimit.RunAsync(stop => DtlsDatagramChannel.OpenAsync(transport, tlsProvider, context.Url.IdnHost, CoapRequest.PortOf(context.Url), context.TimeProvider, stop)).ConfigureAwait(false);
        connectLimit.Stop();
        await using (secured.ConfigureAwait(false))
        {
            context.Events.ReportInfo($"SSL connection using DTLSv1.2 / {secured.CipherName}");
            return await ExchangeAsync(context, secured, request, output).ConfigureAwait(false);
        }
    }

    /// <summary>Sends <paramref name="request" /> over <paramref name="channel" />, block-wise or as an observation, and writes the response.</summary>
    private async ValueTask<TransferResult> ExchangeAsync(ITransferContext context, IDatagramChannel channel, CoapMessage request, Stream output)
    {
        context.Progress.ReportTransferStarted();
        var exchange = new CoapExchange(channel, context.TimeProvider);
        TimeSpan initialTimeout = InitialTimeoutOf(randomBytes(1)[0]);
        if (context.FindContext<CoapObserveContext>() is not null)
        {
            CoapMessage registration = CoapObservation.RegistrationOf(request);
            return await ObserveAsync(context, channel, registration, exchange.RunAsync(registration, initialTimeout, context.CancellationToken), output).ConfigureAwait(false);
        }

        var blockwise = new CoapBlockwiseTransfer((message, stop) => exchange.RunAsync(message, initialTimeout, stop));
        CoapMessage response = await blockwise.RunAsync(request, context.CancellationToken).ConfigureAwait(false);
        TransferResult result = await WriteResponseAsync(context, response, output).ConfigureAwait(false);
        return FailIfStoppedEarly(result, blockwise);
    }

    // An upload or download the server cut short is never a success: exit 55 (ADR-1816) or 56 (ADR-1870), unless -f or
    // --fail-with-body already failed it.
    private static TransferResult FailIfStoppedEarly(TransferResult result, CoapBlockwiseTransfer blockwise)
    {
        if (result.ExitCode != CurlExitCode.Ok)
        {
            return result;
        }

        if (blockwise.UploadStoppedEarly is { } upload)
        {
            return result with { ExitCode = CurlExitCode.SendError, ErrorMessage = upload };
        }

        return blockwise.DownloadStoppedEarly is { } download
            ? result with { ExitCode = CurlExitCode.RecvError, ErrorMessage = download }
            : result;
    }

    /// <summary>
    /// Registers an observation (RFC 7641 section 3.1, ADR-1064) and follows its notifications, or writes the
    /// response as a plain GET's when the server answers without an Observe option.
    /// </summary>
    private static async ValueTask<TransferResult> ObserveAsync(ITransferContext context, IDatagramChannel channel, CoapMessage registration, ValueTask<CoapMessage> exchange, Stream output)
    {
        CoapMessage response = await exchange.ConfigureAwait(false);
        return CoapObservation.IsNotification(response)
            ? await new CoapObservation(channel, context.TimeProvider, output).FollowAsync(context, registration, response).ConfigureAwait(false)
            : await WriteResponseAsync(context, response, output).ConfigureAwait(false);
    }

    private async ValueTask<CoapMessage> RequestOfAsync(ITransferContext context)
    {
        CoapCode method = CoapRequest.MethodOf(context);
        byte[] identifier = randomBytes(2);
        return new CoapMessage(
            CoapMessageType.Confirmable,
            method,
            BinaryPrimitives.ReadUInt16BigEndian(identifier),
            randomBytes(TokenLength),
            CoapRequest.UriOptionsOf(context.Url),
            await CoapRequest.PayloadOfAsync(context).ConfigureAwait(false));
    }

    /// <summary>Writes the response and gives the transfer's result carrying the response code (<c>%{response_code}</c>: class times 100 plus detail, 404 for 4.04, EXT-213).</summary>
    private static async ValueTask<TransferResult> WriteResponseAsync(ITransferContext context, CoapMessage response, Stream output)
    {
        TransferResult result = await WriteResponseBodyAsync(context, response, output).ConfigureAwait(false);
        return result with { Report = new TransferReport { ResponseCode = (response.Code.Class * 100) + response.Code.Detail, DownloadSize = result.BytesTransferred } };
    }

    private static async ValueTask<TransferResult> WriteResponseBodyAsync(ITransferContext context, CoapMessage response, Stream output)
    {
        context.Events.ReportInfo($"CoAP response {response.Code}");
        HttpFailMode fail = response.Code.Class >= 4 ? context.Http?.Fail ?? HttpFailMode.None : HttpFailMode.None;
        if (fail == HttpFailMode.Fail)
        {
            return ErrorResponseResult(response);
        }

        await WriteResponseCodeAsync(context, response).ConfigureAwait(false);
        await WriteOutputAsync(context, response.Payload, output).ConfigureAwait(false);
        return fail == HttpFailMode.FailWithBody ? ErrorResponseResult(response) : TransferResult.Success(response.Payload.Length);
    }

    /// <summary>Writes the payload to the output; a file that cannot be written ends the transfer with exit 23, as it does for every other protocol (EXT-223).</summary>
    private static async ValueTask WriteOutputAsync(ITransferContext context, byte[] payload, Stream output)
    {
        try
        {
            await output.WriteAsync(payload, context.CancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new CoapException(CurlExitCode.WriteError, $"Failure writing output to destination, passed {payload.Length} returned 0");
        }
    }

    private static ValueTask WriteResponseCodeAsync(ITransferContext context, CoapMessage response) =>
        context.HeaderOutput is { } headerOutput
            ? headerOutput.WriteAsync(Encoding.ASCII.GetBytes($"CoAP/1.0 {response.Code}\r\n\r\n"), context.CancellationToken)
            : ValueTask.CompletedTask;

    private static TransferResult ErrorResponseResult(CoapMessage response) =>
        TransferResult.Failure(CurlExitCode.HttpReturnedError, $"The requested URL returned error: {response.Code}");
}
