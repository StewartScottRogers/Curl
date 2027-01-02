using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Nats;

/// <summary>
/// Serves <c>nats://[user[:password]@]host[:port]/subject[?request][&amp;count=N]</c> and its TLS form
/// <c>natss://</c> (ADR-1065): without <c>-d</c> it subscribes to the subject and writes each message's
/// payload and a newline; with <c>-d</c> or <c>-T</c> it publishes the data or the uploaded file; with <c>?request</c> it publishes the
/// data with a reply subject and writes the one reply. Under <c>--ssl-reqd</c>, <c>nats://</c> starts TLS after the
/// server's <c>INFO</c> when that offers it, and otherwise ends with exit 64 before <c>CONNECT</c> (ADR-1704).
/// </summary>
/// <param name="connector">Opens the connection, in plain text for <c>natss</c> when a TLS provider is given, else with TLS from the first byte.</param>
/// <param name="newInbox">Gives a fresh reply subject for a request.</param>
/// <param name="tlsProvider">Starts TLS over the plain connection for <c>natss</c>; without one the connector opens TLS from the first byte.</param>
/// <param name="timeProvider">Times how long a server may stay silent before it is taken for a <c>handshake_first</c> one; the system clock when absent.</param>
public sealed class NatsProtocolHandler(IConnector connector, Func<string> newInbox, ITlsProvider? tlsProvider = null, TimeProvider? timeProvider = null) : IProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.UploadFile | RequestOptions.Credentials;

    /// <summary>How long a <c>natss</c> server may stay silent after the connection opens before the client starts TLS, taking it for a <c>handshake_first</c> server.</summary>
    public static readonly TimeSpan SilenceMeansHandshakeFirst = TimeSpan.FromSeconds(2);

    /// <summary>The port a URL without one connects to, the NATS server's default.</summary>
    public const int DefaultPort = 4222;

    internal const string SecureScheme = "natss";

    private const string ConnectionReset = "Recv failure: Connection was reset";

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = ["nats", SecureScheme];

    /// <summary>Gives a fresh reply subject: <c>_INBOX.</c> and 32 random hexadecimal digits.</summary>
    /// <returns>The subject.</returns>
    public static string NewInbox() => "_INBOX." + Guid.NewGuid().ToString("N");

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        // Without a TLS provider nats:// can never upgrade, so --ssl-reqd is refused before connecting.
        if (tlsProvider is null && SslRequiredRefusal.RefusalOf(context, SecureScheme) is { } refusal)
        {
            return refusal;
        }

        try
        {
            return await WholeResultTransfer.RunAsync(context, output => TransferAsync(context, output)).ConfigureAwait(false);
        }
        catch (IOException)
        {
            return TransferResult.Failure(CurlExitCode.RecvError, ConnectionReset);
        }
        catch (NatsException failure)
        {
            return TransferResult.Failure(failure.ExitCode, ServerTextEscaping.EscapeControlCharacters(failure.Message));
        }
    }

    private async ValueTask<TransferResult> TransferAsync(ITransferContext context, Stream output)
    {
        NatsRequest request = NatsRequest.Of(context.Url, await RequestBodyAsync(context).ConfigureAwait(false));
        if (request.Kind != NatsRequestKind.Subscribe)
        {
            NatsSubject.RefuseWildcardToPublish(request.Subject);
        }

        bool isSecure = string.Equals(context.Url.Scheme, SecureScheme, StringComparison.OrdinalIgnoreCase);
        ConnectTarget target = TargetFor(context, isSecure);
        ConnectResult connect = await connector.ConnectAsync(target, context.CancellationToken).ConfigureAwait(false);
        if (connect.Connection is not { } connection)
        {
            return new TransferResult(connect.ExitCode, 0, connect.ErrorMessage) { IsConnectionRefused = connect.IsConnectionRefused };
        }

        context.Progress.ReportTransferStarted();
        var session = new NatsSession(connection, context, newInbox, output);
        NatsTlsUpgrade? upgrade = UpgradeFor(context, isSecure);
        TransferResult result = await ExchangeAsync(session, request, isSecure, upgrade).ConfigureAwait(false);
        await session.Connection.DisposeAsync().ConfigureAwait(false);
        return result;
    }

    private ConnectTarget TargetFor(ITransferContext context, bool isSecure)
    {
        CurlUrl url = context.Url;
        return new ConnectTarget(url.IdnHost, url.Port >= 0 ? url.Port : DefaultPort, isSecure && tlsProvider is null)
        {
            Proxy = context.Proxy,
            Events = context.Events,
            DiagnosticLog = context.DiagnosticLog,
        };
    }

    // natss:// always starts TLS itself; nats:// does so only under --ssl-reqd, and only when the server offers it.
    private NatsTlsUpgrade? UpgradeFor(ITransferContext context, bool isSecure) =>
        tlsProvider is not null && (isSecure || context.SslLevel == TransportSecurityLevel.Required)
            ? new NatsTlsUpgrade(tlsProvider, context.Url.IdnHost, context.Events, SilenceMeansHandshakeFirst, timeProvider ?? TimeProvider.System, OnlyWhenOffered: !isSecure)
            : null;

    /// <summary>
    /// Gives the payload to publish: <c>-d</c>'s data when there is any, otherwise the whole
    /// <c>-T</c> upload, otherwise none (a subscription).
    /// </summary>
    private static async ValueTask<ReadOnlyMemory<byte>?> RequestBodyAsync(ITransferContext context)
    {
        if (context.PostData is not null || context.Upload is not { } upload)
        {
            return context.PostData;
        }

        using var body = new MemoryStream();
        try
        {
            await upload.CopyToAsync(body, context.CancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure)
        {
            throw new NatsException(CurlExitCode.ReadError, "Failed to read the upload: " + failure.Message);
        }

        return body.ToArray();
    }

    private static async ValueTask<TransferResult> ExchangeAsync(NatsSession session, NatsRequest request, bool isSecure, NatsTlsUpgrade? upgrade)
    {
        try
        {
            long written = await session.RunAsync(request, isSecure, upgrade).ConfigureAwait(false);
            return TransferResult.Success(written) with { Report = new TransferReport { DownloadSize = written, TlsUpgradeCompletedAt = session.TlsUpgradeCompletedAt } };
        }
        catch (NatsException failure)
        {
            return TransferResult.Failure(failure.ExitCode, ServerTextEscaping.EscapeControlCharacters(failure.Message)) with { Report = new TransferReport { UploadSize = session.PayloadBytesSent, UploadSizeIsFinal = true, TlsUpgradeCompletedAt = session.TlsUpgradeCompletedAt } };
        }
    }
}
