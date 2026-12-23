using System.Globalization;
using System.Net;
using System.Text;
using Curl.Extended.Protocol.Amqp1.Frames;
using Curl.Extended.Protocol.Amqp1.Types;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Amqp1.Client;

/// <summary>
/// The AMQP 1.0 client flow over any byte transport: SASL (<see cref="Amqp1SaslNegotiation"/>), the
/// <c>AMQP 0 1.0.0</c> headers, open, begin and attach on channel 0 and handle 0 (Part 2 sections 2.4 to 2.7). With a
/// body it attaches as sender to the address as target, waits for link credit, transfers the body as one data section
/// (split across frames by the peer's max-frame-size) and waits for the accepted outcome (Part 3 section 3.4).
/// Otherwise it attaches as receiver from the address as source, grants one credit, reads the one message, writes its body to the output and then settles it
/// accepted, or released when the write fails (EXT-204). Then detach, end and close. Failures end as ADR-1062 maps them.
/// When the peer's open carries an idle-time-out, an empty frame goes out every half of it, timed on
/// <paramref name="timeProvider"/>, until the flow ends (Part 2 section 2.4.5).
/// </summary>
internal sealed class Amqp1ClientFlow(IConnection transport, Stream output, ITransferProgress progress, TimeProvider timeProvider, CancellationToken cancellationToken)
{
    /// <summary>The session's incoming and outgoing window, in transfers.</summary>
    internal const uint SessionWindow = 2048;

    /// <summary>The largest frame the client accepts, sent in open, and the largest it writes.</summary>
    internal const uint MaxFrameSize = 65536;

    /// <summary>The name of the one link the flow attaches.</summary>
    internal const string LinkName = "curl";

    private const uint Handle = 0;

    private const ushort Channel = 0;

    private readonly CancellationTokenSource exchangeStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

    private Amqp1FrameChannel? frameChannel;

    private Amqp1FrameChannel channel => frameChannel ??= new(transport, exchangeStop.Token);

    private uint frameSize = MaxFrameSize;

    private object? nextIncomingId;

    private uint linkCredit;

    private Task heartbeats = Task.CompletedTask;

    /// <summary>The body bytes written to the output so far.</summary>
    internal long BytesWritten { get; private set; }

    /// <summary>The body bytes sent to the broker so far: the whole body once every transfer frame of its message is sent, even when the broker then refuses it (BL-6669).</summary>
    internal long BodyBytesSent { get; private set; }

    /// <summary>
    /// Runs the flow against <paramref name="address"/>: sends <paramref name="body"/> to it, or receives one message
    /// from it when there is none.
    /// </summary>
    internal async ValueTask RunAsync(NetworkCredential? credentials, string hostname, string containerId, string address, ReadOnlyMemory<byte>? body)
    {
        using var heartbeatStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using (exchangeStop)
        {
            Task exchange = ExchangeAsync(credentials, hostname, containerId, address, body, heartbeatStop.Token);
            await exchange.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await heartbeatStop.CancelAsync().ConfigureAwait(false);
            await heartbeats.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            // Only a failed heartbeat cancels the exchange when the caller did not: that failure is the result.
            bool stoppedByHeartbeat = exchange.IsCanceled && !cancellationToken.IsCancellationRequested;
            await (stoppedByHeartbeat ? heartbeats : Task.CompletedTask).ConfigureAwait(false);
            await exchange.ConfigureAwait(false);
        }
    }

    /// <summary>The exchange <see cref="RunAsync"/> runs, starting the empty frames once the peer's open asks for them.</summary>
    private async Task ExchangeAsync(NetworkCredential? credentials, string hostname, string containerId, string address, ReadOnlyMemory<byte>? body, CancellationToken heartbeatStop)
    {
        try
        {
            await Amqp1SaslNegotiation.NegotiateAsync(channel, credentials, hostname).ConfigureAwait(false);
            await channel.SendHeaderAsync(Amqp1ProtocolHeader.AmqpProtocolId).ConfigureAwait(false);
            await channel.ReceiveHeaderAsync(Amqp1ProtocolHeader.AmqpProtocolId).ConfigureAwait(false);
            await OpenSessionAsync(hostname, containerId, heartbeatStop).ConfigureAwait(false);
            await AttachAsync(address, isSender: body is not null).ConfigureAwait(false);
            await (body is { } message ? SendMessageAsync(message) : ReceiveMessageAsync()).ConfigureAwait(false);
            await CloseAsync().ConfigureAwait(false);
        }
        catch (Amqp1MalformedEncodingException malformed)
        {
            throw Amqp1ClientMessages.Malformed(malformed.Message);
        }
    }

    /// <summary>
    /// The bytes an amqp-value or amqp-sequence element writes to the output: binary as is, a string or symbol in
    /// UTF-8, a boolean, number or timestamp (its milliseconds) as invariant text, nothing for null, and
    /// <see langword="null" /> for a value with no such form: a list, map, array, described value or decimal.
    /// </summary>
    internal static byte[]? OutputBytesOf(object? value) => value is byte[] binary ? binary : TextOf(value) is { } text ? Encoding.UTF8.GetBytes(text) : null;

    private static string? TextOf(object? value) => value switch
    {
        null => "",
        string text => text,
        Amqp1Symbol symbol => symbol.Value,
        _ => ScalarTextOf(value),
    };

    private static string? ScalarTextOf(object value) => value switch
    {
        bool flag => flag ? "true" : "false",
        Amqp1Timestamp timestamp => timestamp.MillisecondsSinceUnixEpoch.ToString(CultureInfo.InvariantCulture),
        IFormattable scalar => scalar.ToString(null, CultureInfo.InvariantCulture),
        _ => null,
    };

    private static string KindOf(object? value) => value switch
    {
        Amqp1Map => "a map",
        Amqp1Array => "an array",
        Amqp1Described => "a described value",
        Amqp1Decimal => "a decimal",
        _ => "a list",
    };

    private static Amqp1Frame Frame(Amqp1CompositeType type, params (string FieldName, object? Value)[] fields) =>
        Amqp1Frame.ForPerformative(Channel, Amqp1Composite.Create(type, fields));

    private static object Terminus(Amqp1CompositeType type, string? address) =>
        (address is null ? Amqp1Composite.Create(type) : Amqp1Composite.Create(type, ("address", address))).ToDescribed();

    /// <summary>Sends an empty frame every <paramref name="interval"/> until <paramref name="stop"/> is cancelled.</summary>
    private async Task SendHeartbeatsAsync(TimeSpan interval, CancellationToken stop)
    {
        try
        {
            while (true)
            {
                await Task.Delay(interval, timeProvider, stop).ConfigureAwait(false);
                await channel.SendAsync(Amqp1Frame.Heartbeat()).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // The flow has ended or was cancelled; its own outcome stands.
        }
    }

    private async ValueTask OpenSessionAsync(string hostname, string containerId, CancellationToken heartbeatStop)
    {
        await channel.SendAsync(Frame(Amqp1CompositeType.Open,
            ("container-id", containerId), ("hostname", hostname), ("max-frame-size", MaxFrameSize))).ConfigureAwait(false);
        var (open, _) = await ReceiveAsync(Amqp1CompositeType.Open).ConfigureAwait(false);
        frameSize = open["max-frame-size"] is uint peerSize ? Math.Min(peerSize, MaxFrameSize) : MaxFrameSize;
        if (open["idle-time-out"] is uint idleTimeOut && idleTimeOut > 0)
        {
            heartbeats = SendHeartbeatsAsync(TimeSpan.FromMilliseconds(idleTimeOut / 2.0), heartbeatStop);
            _ = heartbeats.ContinueWith(_ => exchangeStop.Cancel(), CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
        await channel.SendAsync(Frame(Amqp1CompositeType.Begin,
            ("next-outgoing-id", 0u), ("incoming-window", SessionWindow), ("outgoing-window", SessionWindow))).ConfigureAwait(false);
        var (begin, _) = await ReceiveAsync(Amqp1CompositeType.Begin).ConfigureAwait(false);
        nextIncomingId = begin["next-outgoing-id"];
    }

    private async ValueTask AttachAsync(string address, bool isSender)
    {
        await channel.SendAsync(Frame(Amqp1CompositeType.Attach,
            ("name", LinkName), ("handle", Handle), ("role", !isSender),
            ("source", Terminus(Amqp1CompositeType.Source, isSender ? null : address)),
            ("target", Terminus(Amqp1CompositeType.Target, isSender ? address : null)),
            ("initial-delivery-count", isSender ? 0u : null))).ConfigureAwait(false);
        await ReceiveAsync(Amqp1CompositeType.Attach).ConfigureAwait(false);
    }

    private async ValueTask SendMessageAsync(ReadOnlyMemory<byte> body)
    {
        while (linkCredit == 0)
        {
            await ReceiveAsync(Amqp1CompositeType.Flow).ConfigureAwait(false);
        }

        byte[] message = Amqp1MessageCodec.Write([DurableHeader, new Amqp1Section(Amqp1SectionType.Data, body.ToArray())]);
        int perFrame = (int)frameSize - Amqp1FrameCodec.HeaderLength - Amqp1Writer.Encode(Transfer(more: true).ToDescribed()).Length;
        for (var offset = 0; offset < message.Length; offset += perFrame)
        {
            int length = Math.Min(perFrame, message.Length - offset);
            await channel.SendAsync(Amqp1Frame.ForPerformative(Channel, Transfer(offset + length < message.Length), message.AsSpan(offset, length))).ConfigureAwait(false);
            progress.ReportUploaded(offset + length, message.Length);
        }

        BodyBytesSent = body.Length;
        await WaitForAcceptedAsync().ConfigureAwait(false);
    }

    /// <summary>The header section every sent message begins with: durable, so a message the broker accepted survives its restart (EXT-196).</summary>
    internal static Amqp1Section DurableHeader { get; } =
        new(Amqp1SectionType.Header, Amqp1Composite.Create(Amqp1CompositeType.Header, ("durable", true)));

    private static Amqp1Composite Transfer(bool more) => Amqp1Composite.Create(Amqp1CompositeType.Transfer,
        ("handle", Handle), ("delivery-id", 0u), ("delivery-tag", new byte[] { 0 }), ("message-format", 0u), ("settled", false), ("more", more));

    private async ValueTask WaitForAcceptedAsync()
    {
        while (true)
        {
            var (disposition, _) = await ReceiveAsync(Amqp1CompositeType.Disposition).ConfigureAwait(false);
            var outcome = disposition["state"] is { } state ? Amqp1Composite.Read(state) : null;
            if (outcome?.Type == Amqp1CompositeType.Accepted)
            {
                return;
            }

            if (outcome is not null && outcome.Type != Amqp1CompositeType.Received)
            {
                throw Amqp1ClientMessages.NotAccepted(outcome);
            }
        }
    }

    private async ValueTask ReceiveMessageAsync()
    {
        await channel.SendAsync(Frame(Amqp1CompositeType.Flow,
            ("next-incoming-id", nextIncomingId), ("incoming-window", SessionWindow), ("next-outgoing-id", 0u),
            ("outgoing-window", SessionWindow), ("handle", Handle), ("delivery-count", 0u), ("link-credit", 1u))).ConfigureAwait(false);
        var (first, payload) = await ReceiveTransferAsync().ConfigureAwait(false);
        List<ReadOnlyMemory<byte>> payloads = [payload];
        for (var transfer = first; true.Equals(transfer["more"]);)
        {
            (transfer, payload) = await ReceiveTransferAsync().ConfigureAwait(false);
            if (transfer["delivery-id"] is { } deliveryId && !deliveryId.Equals(first["delivery-id"]))
            {
                throw Amqp1ClientMessages.DeliveryIdChanged(first["delivery-id"], deliveryId);
            }

            payloads.Add(payload);
        }

        await WriteBodyThenSettleAsync(first, payloads).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes the message body, then settles the delivery accepted; when the write fails, or the body holds a value
    /// that cannot be written (EXT-261), it is settled released and the failure is raised, so the message is not consumed (EXT-204).
    /// </summary>
    private async ValueTask WriteBodyThenSettleAsync(Amqp1Composite firstTransfer, List<ReadOnlyMemory<byte>> payloads)
    {
        Amqp1ClientException? writeFailure = null;
        try
        {
            // The whole body is turned into bytes first, so a value that cannot be written leaves no part of the message in the output.
            foreach (byte[] piece in Amqp1MessageCodec.Read(payloads).SelectMany(BodyPiecesOf).ToList())
            {
                await WriteOutputAsync(piece).ConfigureAwait(false);
            }
        }
        catch (Amqp1ClientException failure)
        {
            writeFailure = failure;
        }

        if (writeFailure is null)
        {
            // Accepting the delivery takes the message off its node, so --retry must not empty it from the output (ADR-1692).
            await UnrepeatableOutput.FlushDeclaringUnrepeatableAsync(output, cancellationToken).ConfigureAwait(false);
        }

        await SettleAsync(firstTransfer, writeFailure is null ? Amqp1CompositeType.Accepted : Amqp1CompositeType.Released).ConfigureAwait(false);
        if (writeFailure is not null)
        {
            throw writeFailure;
        }
    }

    /// <summary>Settles the received delivery with <paramref name="outcome"/>, unless the sender sent it already settled: accepted once the body is written, released when the write failed so the message is not consumed (EXT-204).</summary>
    private async ValueTask SettleAsync(Amqp1Composite firstTransfer, Amqp1CompositeType outcome)
    {
        if (!true.Equals(firstTransfer["settled"]))
        {
            await channel.SendAsync(Frame(Amqp1CompositeType.Disposition, ("role", true), ("first", firstTransfer["delivery-id"]),
                ("settled", true), ("state", Amqp1Composite.Create(outcome).ToDescribed()))).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The next transfer, which must be on the one handle the flow attached: a transfer on any other handle ends the
    /// session with error amqp:session:unattached-handle (Part 2 sections 2.7.5 and 2.8.16) and fails the transfer.
    /// A transfer marked aborted fails the transfer too.
    /// </summary>
    private async ValueTask<(Amqp1Composite Performative, ReadOnlyMemory<byte> Payload)> ReceiveTransferAsync()
    {
        var (transfer, payload) = await ReceiveAsync(Amqp1CompositeType.Transfer).ConfigureAwait(false);
        if (!Handle.Equals(transfer["handle"]))
        {
            await channel.SendAsync(Frame(Amqp1CompositeType.End, ("error", Amqp1Composite.Create(Amqp1CompositeType.Error,
                ("condition", new Amqp1Symbol(Amqp1ClientMessages.UnattachedHandleCondition))).ToDescribed()))).ConfigureAwait(false);
            throw Amqp1ClientMessages.UnattachedHandle(transfer["handle"]);
        }

        // An aborted delivery is discarded: nothing of it is written or settled (ADR-1749).
        return true.Equals(transfer["aborted"]) ? throw Amqp1ClientMessages.DeliveryAborted() : (transfer, payload);
    }

    /// <summary>The byte runs a body section writes, one for data or amqp-value and one for each amqp-sequence element; none for any other section.</summary>
    private static IEnumerable<byte[]> BodyPiecesOf(Amqp1Section section)
    {
        if (section.Type == Amqp1SectionType.Data || section.Type == Amqp1SectionType.AmqpValue)
        {
            return [WritableBytesOf(section.Value)];
        }

        return section.Type == Amqp1SectionType.AmqpSequence ? ((IReadOnlyList<object?>)section.Value!).Select(WritableBytesOf) : [];
    }

    private static byte[] WritableBytesOf(object? value) => OutputBytesOf(value) ?? throw Amqp1ClientMessages.BodyNotWritable(KindOf(value));

    private async ValueTask WriteOutputAsync(byte[] bytes)
    {
        try
        {
            await output.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            // A loss the output would report only at the transfer's end must show now, before the settle (ADR-1688, EXT-217).
            await OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(output, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new Amqp1ClientException(CurlExitCode.WriteError, $"Failure writing output to destination, passed {bytes.Length} returned 0");
        }

        BytesWritten += bytes.Length;
        progress.ReportDownloaded(BytesWritten, null);
    }

    private async ValueTask CloseAsync()
    {
        await channel.SendAsync(Frame(Amqp1CompositeType.Detach, ("handle", Handle), ("closed", true))).ConfigureAwait(false);
        await ReceiveAsync(Amqp1CompositeType.Detach).ConfigureAwait(false);
        await channel.SendAsync(Frame(Amqp1CompositeType.End)).ConfigureAwait(false);
        await ReceiveAsync(Amqp1CompositeType.End).ConfigureAwait(false);
        await channel.SendAsync(Frame(Amqp1CompositeType.Close)).ConfigureAwait(false);
        await ReceiveAsync(Amqp1CompositeType.Close).ConfigureAwait(false);
    }

    /// <summary>
    /// The next performative of type <paramref name="expected"/>, passing over flow frames the flow does not wait for
    /// but keeping the link credit each grants.
    /// A detach, end or close carrying an error, or any other performative, ends the transfer; a close or detach the
    /// flow did not ask for is first answered in kind.
    /// </summary>
    private async ValueTask<(Amqp1Composite Performative, ReadOnlyMemory<byte> Payload)> ReceiveAsync(Amqp1CompositeType expected)
    {
        while (true)
        {
            var (performative, payload) = await channel.ReceiveAsync().ConfigureAwait(false);
            await AnswerUnaskedEndingAsync(performative, expected).ConfigureAwait(false);
            if (IsAwaited(performative, expected))
            {
                return (performative, payload);
            }
        }
    }

    /// <summary>
    /// Answers a close the flow did not ask for with a close (Part 2 section 2.4.3), and a detach it did not ask for
    /// with a detach of the same closed flag (Part 2 sections 2.6.5 and 2.6.6), before the failure is reported.
    /// </summary>
    private async ValueTask AnswerUnaskedEndingAsync(Amqp1Composite performative, Amqp1CompositeType expected)
    {
        if (performative.Type == expected)
        {
            return;
        }

        if (performative.Type == Amqp1CompositeType.Close)
        {
            await channel.SendAsync(Frame(Amqp1CompositeType.Close)).ConfigureAwait(false);
        }
        else if (performative.Type == Amqp1CompositeType.Detach)
        {
            await channel.SendAsync(Frame(Amqp1CompositeType.Detach, ("handle", Handle), ("closed", performative["closed"]))).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Whether <paramref name="performative"/> is the <paramref name="expected"/> one, false for a flow passed over;
    /// keeps a flow's link credit and raises the failure for an error or any other performative.
    /// </summary>
    private bool IsAwaited(Amqp1Composite performative, Amqp1CompositeType expected)
    {
        KeepLinkCredit(performative);
        ThrowIfPeerError(performative);
        if (performative.Type != expected && performative.Type != Amqp1CompositeType.Flow)
        {
            throw Amqp1ClientMessages.Unexpected(performative.Type, expected);
        }

        return performative.Type == expected;
    }

    private static void ThrowIfPeerError(Amqp1Composite performative)
    {
        var type = performative.Type;
        bool carriesError = type == Amqp1CompositeType.Detach || type == Amqp1CompositeType.End || type == Amqp1CompositeType.Close;
        if (carriesError && performative["error"] is { } error)
        {
            throw Amqp1ClientMessages.PeerError(type, error);
        }
    }

    private void KeepLinkCredit(Amqp1Composite performative) =>
        linkCredit = performative.Type == Amqp1CompositeType.Flow && performative["link-credit"] is uint credit ? credit : linkCredit;
}
