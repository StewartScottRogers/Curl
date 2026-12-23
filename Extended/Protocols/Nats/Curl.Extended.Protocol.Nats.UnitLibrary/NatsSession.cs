using System.Globalization;
using System.Text;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Nats;

/// <summary>
/// Runs one NATS transfer over an open connection (NATS client protocol): reads INFO, sends CONNECT,
/// the request's SUB, UNSUB and PUB lines and a PING, answers the server's PINGs, and writes the
/// messages the request asks for to the output (ADR-1065). A status 100 message is neither written nor counted, its reply subject is answered, and so no
/// subscription sets an <c>UNSUB</c> limit (ADR-1764, ADR-1777).
/// </summary>
/// <param name="connection">The connection.</param>
/// <param name="context">The transfer, for its credentials, output and cancellation.</param>
/// <param name="newInbox">Gives a fresh reply subject for a request.</param>
/// <param name="output">Where the messages are written.</param>
internal sealed class NatsSession(IConnection connection, ITransferContext context, Func<string> newInbox, Stream output)
{
    /// <summary>The <c>sid</c> of the one subscription a transfer makes.</summary>
    public const string SubscriptionId = "1";

    private static readonly byte[] NoRespondersStatus = "NATS/1.0 503"u8.ToArray();

    private const string AuthorizationViolation = "Authorization Violation";

    private NatsWireReader reader = new(connection);

    private long maxPayload = NatsServerInfo.DefaultMaxPayload;

    private long written;

    /// <summary>Gets the payload bytes the session wrote to the connection: <c>0</c> until the PUB line is sent, so a payload refused for the server's <c>max_payload</c> sent none (BL-6669).</summary>
    public long PayloadBytesSent { get; private set; }

    /// <summary>Gets the clock stamp at which the in-stream TLS handshake finished, or <see langword="null"/> when the session started none or it failed (EXT-227).</summary>
    public long? TlsUpgradeCompletedAt { get; private set; }

    private int received;

    /// <summary>Gets the connection the transfer runs over now: the TLS one once the session upgraded it, so the caller disposes the right one.</summary>
    public IConnection Connection { get; private set; } = connection;

    /// <summary>Runs the transfer.</summary>
    /// <param name="request">What the URL and <c>-d</c> ask for.</param>
    /// <param name="isSecure">Whether the connection is TLS.</param>
    /// <param name="upgrade">How to start TLS over the plain connection, or <see langword="null"/> when the connection is already what the scheme asks for.</param>
    /// <returns>The bytes written to the output.</returns>
    /// <exception cref="NatsException">The server refused, failed or broke the protocol.</exception>
    public async ValueTask<long> RunAsync(NatsRequest request, bool isSecure, NatsTlsUpgrade? upgrade = null)
    {
        NatsServerInfo info = NatsServerInfo.Parse(await ReadInfoLineAsync(upgrade).ConfigureAwait(false));
        bool isEncrypted = isSecure || TlsUpgradeCompletedAt is not null;
        if (!isEncrypted && info.TlsRequired)
        {
            throw new NatsException(CurlExitCode.SslConnectError, NatsMessages.TlsRequired);
        }

        maxPayload = info.MaxPayload;
        await SendAsync([.. NatsConnect.LineFor(isEncrypted, context.Credentials, request.Kind == NatsRequestKind.Request), .. OpeningLinesOf(request), .. NatsConnect.Line(NatsOperations.Ping)]).ConfigureAwait(false);
        PayloadBytesSent = request.Payload?.Length ?? 0;
        while (await reader.ReadLineAsync(context.CancellationToken).ConfigureAwait(false) is { } line)
        {
            if (await IsDoneAfterAsync(line, request).ConfigureAwait(false))
            {
                return written;
            }
        }

        return request.Kind == NatsRequestKind.Subscribe
            ? written
            : throw new NatsException(CurlExitCode.GotNothing, NatsMessages.ClosedBeforeReply);
    }

    private async ValueTask<string> ReadInfoLineAsync(NatsTlsUpgrade? upgrade)
    {
        if (upgrade is null)
        {
            return await reader.ReadLineAsync(context.CancellationToken).ConfigureAwait(false) ?? string.Empty;
        }

        if (upgrade.OnlyWhenOffered)
        {
            return await UpgradeWhenOfferedAsync(upgrade).ConfigureAwait(false);
        }

        string? plainInfo = await ReadPlainInfoLineAsync(upgrade).ConfigureAwait(false);
        if (plainInfo is not null)
        {
            _ = NatsServerInfo.Parse(plainInfo);
        }

        await UpgradeAsync(upgrade).ConfigureAwait(false);
        return plainInfo ?? await reader.ReadLineAsync(context.CancellationToken).ConfigureAwait(false) ?? string.Empty;
    }

    /// <summary>Reads the plain <c>INFO</c> line and starts TLS when it offers it; otherwise the transfer ends before <c>CONNECT</c> (ADR-1704).</summary>
    private async ValueTask<string> UpgradeWhenOfferedAsync(NatsTlsUpgrade upgrade)
    {
        string line = await reader.ReadLineAsync(context.CancellationToken).ConfigureAwait(false) ?? string.Empty;
        NatsServerInfo info = NatsServerInfo.Parse(line);
        if (!info.TlsRequired && !info.TlsAvailable)
        {
            TransferResult refusal = SslRequiredRefusal.Result(context.Url.Scheme, NatsProtocolHandler.SecureScheme);
            throw new NatsException(refusal.ExitCode, refusal.ErrorMessage!);
        }

        await UpgradeAsync(upgrade).ConfigureAwait(false);
        return line;
    }

    /// <summary>Reads the plain <c>INFO</c> line, or gives <see langword="null"/> when the server stays silent: it waits for the client's hello.</summary>
    private async ValueTask<string?> ReadPlainInfoLineAsync(NatsTlsUpgrade upgrade)
    {
        using var silence = new CancellationTokenSource(upgrade.SilenceMeansHandshakeFirst, upgrade.Time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, silence.Token);
        try
        {
            return await reader.ReadLineAsync(either.Token).ConfigureAwait(false) ?? string.Empty;
        }
        catch (OperationCanceledException) when (silence.IsCancellationRequested && !context.CancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private async ValueTask UpgradeAsync(NatsTlsUpgrade upgrade)
    {
        ConnectResult secured = await upgrade.TlsProvider
            .AuthenticateAsClientAsync(Connection, upgrade.Host, upgrade.Events, context.CancellationToken)
            .ConfigureAwait(false);
        if (secured.Connection is not { } secureConnection)
        {
            throw new NatsException(secured.ExitCode, secured.ErrorMessage!);
        }

        Connection = secureConnection;
        TlsUpgradeCompletedAt = context.TimeProvider.GetTimestamp();
        reader = new NatsWireReader(secureConnection);
    }

    private static NatsException ErrorOf(string line)
    {
        string text = line[NatsOperations.Error.Length..].Trim().Trim('\'');
        return text.Equals(AuthorizationViolation, StringComparison.OrdinalIgnoreCase)
            ? new NatsException(CurlExitCode.LoginDenied, $"NATS server refused the login: {text}")
            : new NatsException(CurlExitCode.WeirdServerReply, $"NATS server error: {text}");
    }

    private static byte[] SubscribeLines(string subject) => NatsConnect.Line($"SUB {subject} {SubscriptionId}");

    private byte[] OpeningLinesOf(NatsRequest request) => request.Kind switch
    {
        NatsRequestKind.Subscribe => SubscribeLines(request.Subject),
        NatsRequestKind.Publish => PublishLines(request.Subject, null, request.Payload!.Value),
        _ => RequestLines(request),
    };

    private byte[] RequestLines(NatsRequest request)
    {
        string inbox = newInbox();
        return [.. SubscribeLines(inbox), .. PublishLines(request.Subject, inbox, request.Payload ?? ReadOnlyMemory<byte>.Empty)];
    }

    private byte[] PublishLines(string subject, string? replyTo, ReadOnlyMemory<byte> payload) =>
        payload.Length <= maxPayload
            ? NatsConnect.Publish(subject, replyTo, payload.Span)
            : throw new NatsException(CurlExitCode.FilesizeExceeded, string.Create(CultureInfo.InvariantCulture, $"NATS payload of {payload.Length} bytes is larger than the server's max_payload of {maxPayload}"));

    private async ValueTask<bool> IsDoneAfterAsync(string line, NatsRequest request)
    {
        switch (NatsOperations.OperationOf(line).ToUpperInvariant())
        {
            case NatsOperations.Message or NatsOperations.HeaderMessage:
                return await DeliverAsync(NatsMessageLine.Parse(line, maxPayload), request).ConfigureAwait(false);
            case NatsOperations.Ping:
                await SendAsync(NatsConnect.Line(NatsOperations.Pong)).ConfigureAwait(false);
                return false;
            case NatsOperations.Pong:
                return request.Kind == NatsRequestKind.Publish;
            case NatsOperations.Error:
                throw ErrorOf(line);
            case NatsOperations.Ok or NatsOperations.Info:
                return false;
            default:
                throw new NatsException(CurlExitCode.WeirdServerReply, $"NATS server sent an unexpected line: {line}");
        }
    }

    /// <summary>Gives the status of a header block whose <c>NATS/1.0</c> line states one of 400 or above, else <see langword="null"/>.</summary>
    private static string? ErrorStatusOf(ReadOnlySpan<byte> headers)
    {
        string line = Encoding.ASCII.GetString(headers).Split('\r')[0];
        return line.StartsWith("NATS/1.0 4", StringComparison.Ordinal) || line.StartsWith("NATS/1.0 5", StringComparison.Ordinal)
            ? line["NATS/1.0 ".Length..]
            : null;
    }

    /// <summary>
    /// Gives whether a message is a status to wait past; a status that is a failure throws. A status 100 message is the
    /// server's own (a JetStream idle heartbeat or flow control), never one that was published (ADR-1777).
    /// </summary>
    private static bool IsPassedOver(ReadOnlySpan<byte> headers, NatsRequestKind kind)
    {
        if (headers.StartsWith(NoRespondersStatus))
        {
            throw new NatsException(CurlExitCode.RecvError, NatsMessages.NoResponders);
        }

        if (kind == NatsRequestKind.Request && ErrorStatusOf(headers) is { } status)
        {
            // A JetStream pull that ends without a message answers 404 or 408, which is not an empty message (ADR-1749).
            throw new NatsException(CurlExitCode.RecvError, $"NATS server answered the request with status {status}");
        }

        return headers.StartsWith("NATS/1.0 100"u8);
    }

    private async ValueTask<bool> DeliverAsync(NatsMessageLine message, NatsRequest request)
    {
        byte[] body = await reader.ReadPayloadAsync(message.HeaderLength + message.PayloadLength, context.CancellationToken).ConfigureAwait(false);
        if (IsPassedOver(body.AsSpan(0, message.HeaderLength), request.Kind))
        {
            await AnswerFlowControlAsync(message, body.AsMemory(0, message.HeaderLength)).ConfigureAwait(false);
            return false;
        }

        byte[] payload = body[message.HeaderLength..];
        await WriteOutputAsync(payload, endsMessage: false).ConfigureAwait(false);
        if (request.Kind == NatsRequestKind.Request)
        {
            return true;
        }

        await WriteOutputAsync("\n"u8.ToArray(), endsMessage: true).ConfigureAwait(false);
        received++;
        return received == request.MaxMessages;
    }

    // A JetStream flow control message names the subject to answer in its reply subject; a heartbeat to a stalled consumer
    // names it in a Nats-Consumer-Stalled header. The server holds back messages until an empty one is published there.
    private async ValueTask AnswerFlowControlAsync(NatsMessageLine status, ReadOnlyMemory<byte> headers)
    {
        if ((status.ReplyTo ?? StalledSubjectOf(headers.Span)) is { } subject)
        {
            await SendAsync(NatsConnect.Publish(subject, null, [])).ConfigureAwait(false);
        }
    }

    private static string? StalledSubjectOf(ReadOnlySpan<byte> headers)
    {
        const string stalled = "Nats-Consumer-Stalled:";
        string? line = Array.Find(Encoding.ASCII.GetString(headers).Split("\r\n"), header => header.StartsWith(stalled, StringComparison.OrdinalIgnoreCase));
        return line?[stalled.Length..].Trim();
    }

    /// <summary>Writes bytes of a message to the output; a failed write is curl's write error, not a lost connection.
    /// The write that ends a subscribed message declares it unrepeatable.</summary>
    private async ValueTask WriteOutputAsync(byte[] bytes, bool endsMessage)
    {
        try
        {
            await output.WriteAsync(bytes, context.CancellationToken).ConfigureAwait(false);
            if (endsMessage)
            {
                // Core NATS keeps no message for a later subscriber, so --retry must not empty it from the output (ADR-1692).
                await UnrepeatableOutput.FlushDeclaringUnrepeatableAsync(output, context.CancellationToken).ConfigureAwait(false);
            }
        }
        catch (IOException)
        {
            throw new NatsException(CurlExitCode.WriteError, string.Create(CultureInfo.InvariantCulture, $"Failure writing output to destination, passed {bytes.Length} returned 0"));
        }

        written += bytes.Length;
        context.Progress.ReportDownloaded(written, null);
    }

    private async ValueTask SendAsync(byte[] bytes)
    {
        await Connection.WriteAsync(bytes, context.CancellationToken).ConfigureAwait(false);
        await Connection.FlushAsync(context.CancellationToken).ConfigureAwait(false);
    }
}
