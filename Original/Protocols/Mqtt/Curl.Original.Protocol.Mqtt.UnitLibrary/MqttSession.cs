using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Mqtt;

/// <summary>
/// One MQTT transfer over an open connection, in the order curl 8.21.0's
/// <c>lib/mqtt.c</c> runs it: CONNECT, wait for CONNACK, read the topic from the URL, then
/// either PUBLISH the request data and DISCONNECT, or SUBSCRIBE and write every PUBLISH to
/// the output until the peer disconnects.
/// </summary>
/// <param name="connection">The connection to talk over; the caller owns and disposes it.</param>
/// <param name="output">The stream each received PUBLISH is written to.</param>
/// <param name="progress">
/// Where every write to <paramref name="output" /> is reported, as the running total with the
/// PUBLISH body's length as the expected size, as curl's <c>Curl_pgrsSetDownloadSize</c> sets it
/// (so <c>-m</c> reports <c>with 5 out of 5 bytes received</c>, BL-511 Notes).
/// </param>
/// <param name="events">
/// Where the session is reported as curl 8.21.0's <c>-v</c> and <c>--trace</c> show it
/// (measured, BL-935): the client identifier, each packet sent as a header block, each
/// header byte and CONNACK or SUBACK body received as a header block, each PUBLISH body
/// slice as data, and each <c>mqtt_doing: state [N]</c> line curl's state machine writes.
/// </param>
/// <param name="log">Where each packet sent and received and each step is logged (ADR-0222, BL-928).</param>
/// <param name="maxFileSize">
/// The most bytes one PUBLISH body may hold (<c>--max-filesize</c>), or <see langword="null" />
/// or 0 for no limit. A PUBLISH whose remaining length is larger fails the transfer with exit 63
/// before any of its body is read, as curl 8.21.0's <c>mqtt_doing</c> does (BL-1115).
/// </param>
/// <param name="noBody">
/// Whether the transfer asked for no body (<c>-I</c>). The first PUBLISH body slice is then
/// reported as data and, before anything is written, fails the transfer with exit 8
/// <c>Weird server reply</c>, as curl 8.21.0's <c>cw_download_write</c> does (BL-1310). The
/// <paramref name="maxFileSize" /> check still comes first; a publish is unaffected.
/// </param>
/// <param name="timeProvider">
/// The clock the idle time before a PINGREQ is measured on and waited out with.
/// </param>
/// <param name="cancellationToken">Cancels every read and write.</param>
/// <remarks>
/// <para>
/// While a packet's first byte is awaited, the session sends a PINGREQ (<c>C0 00</c>) and
/// reports <c>mqtt_ping: sent ping request.</c> once more than 60 seconds have passed since
/// it last sent or received anything, as curl 8.21.0's <c>mqtt_ping</c> does with the
/// default <c>CURLOPT_UPKEEP_INTERVAL_MS</c> of 60000 (BL-1116). No second PINGREQ is sent
/// until a PINGRESP arrives. The <c>mqtt_doing: state [0]</c> line curl writes for each idle
/// poll in between is not reproduced; only the one after the PINGREQ is.
/// </para>
/// <para>
/// A received PUBLISH is written as curl writes it: its whole body after the fixed header -
/// the two-byte topic length, the topic, then the payload - with nothing parsed out. It is
/// written as it arrives, one write per run of curl's <c>MQTT_PUB_REMAIN</c> state: each
/// write holds every byte that could be read without waiting, up to 4096, as one of curl's
/// socket reads into its 4096-byte buffer does. Every run after the first writes
/// <c>mqtt_doing: state [6]</c> (measured, BL-1434, BL-1442). A first run that finds nothing
/// waiting writes <c>EEEE AAAAGAIN</c>; a later run is made when the server's next bytes arrive,
/// and for each second they do not, one that writes <c>EEEE AAAAGAIN</c> (measured with curl
/// 8.24.0, STD-578). One cut short by the peer
/// closing is written as far as it got, as curl's is, before the transfer fails with
/// exit 18.
/// </para>
/// <para>
/// A packet with no body is handled as curl 8.24.0's <c>mqtt_doing</c> does (BL-6784): a
/// DISCONNECT ends the transfer, a PINGRESP leaves the session awaiting what it awaited, and
/// any other empty packet is a weird server reply (exit 8). The CONNACK must start with the
/// byte <c>0x20</c>.
/// </para>
/// <para>
/// A failure is thrown as an <see cref="MqttTransferException" /> carrying curl's exit
/// code and message; <see cref="BytesWritten" /> still says how much reached the output.
/// </para>
/// </remarks>
internal sealed class MqttSession(
    IConnection connection,
    Stream output,
    ITransferProgress progress,
    ITransferEvents events,
    MqttDiagnosticLog log,
    long? maxFileSize,
    bool noBody,
    TimeProvider timeProvider,
    CancellationToken cancellationToken)
{
    /// <summary><c>MQTT_FIRST</c>: awaiting a packet's first byte.</summary>
    private const int FirstState = 0;

    /// <summary><c>MQTT_PUB_REMAIN</c>: reading the rest of a PUBLISH body.</summary>
    private const int PublishRemainState = 6;

    /// <summary>
    /// The most bytes one write to the output carries: the size of the buffer curl 8.21.0's
    /// <c>mqtt_read_publish</c> reads a PUBLISH body into, one read per write.
    /// </summary>
    private const int OutputWriteSize = 4096;

    /// <summary>
    /// How long the connection must sit idle before a PINGREQ: curl's
    /// <c>CURL_UPKEEP_INTERVAL_DEFAULT</c> of 60000 ms, which <c>mqtt_ping</c> must exceed,
    /// so the first whole millisecond past it.
    /// </summary>
    private static readonly TimeSpan PingAfterIdle = TimeSpan.FromMilliseconds(60001);

    /// <summary>How long curl's transfer loop waits for the socket before it runs the transfer again anyway.</summary>
    private static readonly TimeSpan IdleRunInterval = TimeSpan.FromSeconds(1);

    private readonly MqttPacketReader reader = new(connection, events, log, cancellationToken);

    /// <summary>Whether a PINGREQ is sent and its PINGRESP not yet received.</summary>
    private bool pingSent;

    /// <summary>Whether the CONNACK is to be followed by exit 43 instead of a SUBSCRIBE: a POST with nothing to publish.</summary>
    private bool refusesPublish;

    /// <summary>The body length of the PUBLISH being written, reported as the expected download size.</summary>
    private long publishLength;

    /// <summary><see cref="BytesWritten" /> as it stood when the PUBLISH being written began.</summary>
    private long bytesWrittenBeforePublish;

    /// <summary>
    /// Gets the number of bytes written to the output so far.
    /// </summary>
    internal long BytesWritten { get; private set; }

    /// <summary>
    /// Gets the timestamp at which the first PUBLISH body byte arrived, which is curl's starttransfer,
    /// or <see langword="null" /> when none did (measured, BL-6229).
    /// </summary>
    internal long? FirstByteReceived { get; private set; }

    /// <summary>
    /// Gets the number of packet bytes sent to the server so far, which curl 8.22.0 reports as
    /// <c>%{size_request}</c> (34 for a subscribe to a one-character topic; CGR-107, BL-3959).
    /// </summary>
    internal long BytesSent { get; private set; }

    /// <summary>
    /// Gets the body length of the latest PUBLISH any of whose body reached the output, as the
    /// progress sink was told; <see langword="null" /> before any. curl's <c>req.size</c>, the
    /// <c>out of</c> number of its timeout message.
    /// </summary>
    internal long? ExpectedTotal { get; private set; }

    /// <summary>
    /// Gets how many bytes of that PUBLISH's body reached the output: curl's
    /// <c>req.bytecount</c>, which starts again at each PUBLISH, so its timeout message counts
    /// one body while <see cref="BytesWritten" /> counts them all (measured, BL-5895). A
    /// PUBLISH header with no body yet leaves both numbers on the one before, as curl does.
    /// </summary>
    internal long PublishBytesWritten { get; private set; }

    /// <summary>
    /// Runs the session to its end.
    /// </summary>
    /// <param name="url">The transfer's URL, whose path names the topic.</param>
    /// <param name="clientIdentifier">The client identifier the CONNECT carries.</param>
    /// <param name="credentials">
    /// The user name and password the CONNECT carries, or <see langword="null" /> for none.
    /// </param>
    /// <param name="postData">
    /// The payload to publish, or <see langword="null" /> to subscribe instead.
    /// </param>
    /// <param name="postWithoutData">
    /// Whether a POST was asked for with nothing to publish, which fails with exit 43 once
    /// the CONNACK has come.
    /// </param>
    /// <returns>
    /// A task that completes when a publish has sent its DISCONNECT, or when the peer has
    /// sent DISCONNECT.
    /// </returns>
    /// <exception cref="MqttTransferException">The session failed; see its exit code.</exception>
    internal async ValueTask RunAsync(
        CurlUrl url,
        string clientIdentifier,
        NetworkCredential? credentials,
        ReadOnlyMemory<byte>? postData,
        bool postWithoutData = false)
    {
        refusesPublish = postWithoutData && postData is null;
        events.ReportInfo(MqttTransferMessages.UsingClientId(clientIdentifier));
        await SendAsync(MqttPackets.BuildConnect(clientIdentifier, credentials), MqttTransferMessages.ConnectNotSent)
            .ConfigureAwait(false);

        // curl runs mqtt_doing once straight after the CONNECT, before any reply can have
        // arrived, and finds nothing to read (measured every time on loopback, BL-935).
        ReportDoingState(FirstState);
        SessionState state = SessionState.AwaitingConnack;
        while (state != SessionState.Done)
        {
            ReportDoingState(FirstState);
            MqttFixedHeader header = await ReadFixedHeaderPingingWhenIdleAsync().ConfigureAwait(false);
            state = header.RemainingLength == 0
                ? StateAfterEmptyPacket(state, header)
                : await ReadPacketAsync(state, header, url, postData).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reads the next fixed header, sending a PINGREQ if the connection sits idle past
    /// <see cref="PingAfterIdle" /> while its first byte is awaited and no PINGREQ is
    /// outstanding.
    /// </summary>
    /// <remarks>
    /// The idle time is counted from when the wait begins, which is straight after the
    /// session last sent or received anything: the CONNECT, a packet handled whole, or the
    /// PINGREQ itself, the moments curl sets <c>lastTime</c>. The clock is read only when a
    /// wait begins, so a peer that has its next packet ready never costs a timer.
    /// </remarks>
    private async ValueTask<MqttFixedHeader> ReadFixedHeaderPingingWhenIdleAsync()
    {
        Task firstByte = reader.WhenNextByteReadyAsync();
        if (!pingSent && !firstByte.IsCompleted)
        {
            await PingIfIdleBeforeAsync(firstByte).ConfigureAwait(false);
        }

        return await reader.ReadFixedHeaderAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Waits until <paramref name="firstByte" /> completes or <see cref="PingAfterIdle" />
    /// passes, and in the second case sends a PINGREQ.
    /// </summary>
    private async ValueTask PingIfIdleBeforeAsync(Task firstByte)
    {
        using CancellationTokenSource stopTimer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (await CompletesWithinAsync(firstByte, PingAfterIdle, stopTimer).ConfigureAwait(false))
        {
            return;
        }

        await SendAsync(MqttPackets.BuildPingRequest()).ConfigureAwait(false);
        pingSent = true;
        events.ReportInfo(MqttTransferMessages.SentPingRequest);
        ReportDoingState(FirstState);
    }

    // Whether awaited completes before the time passes on the session's clock; a cancelled wait throws.
    private async ValueTask<bool> CompletesWithinAsync(Task awaited, TimeSpan time, CancellationTokenSource stopTimer)
    {
        Task timer = Task.Delay(time, timeProvider, stopTimer.Token);
        if (await Task.WhenAny(awaited, timer).ConfigureAwait(false) == awaited)
        {
            await stopTimer.CancelAsync().ConfigureAwait(false);
            return true;
        }

        await timer.ConfigureAwait(false);
        return false;
    }

    /// <summary>
    /// The state after a packet with no body, as curl 8.24.0's <c>MQTT_REMAINING_LENGTH</c> case
    /// sets it: a DISCONNECT ends the transfer, a PINGRESP keeps the state the session was
    /// in, and any other empty packet is a weird server reply.
    /// </summary>
    private SessionState StateAfterEmptyPacket(SessionState state, MqttFixedHeader header)
    {
        switch (header.FirstByte)
        {
            case MqttPackets.DisconnectType:
                events.ReportInfo(MqttTransferMessages.GotDisconnect);
                return SessionState.Done;
            case MqttPackets.PingResponseType:
                events.ReportInfo(MqttTransferMessages.ReceivedPingResponse);
                pingSent = false;
                return state;
            default:
                throw new MqttTransferException(
                    CurlExitCode.WeirdServerReply,
                    MqttTransferMessages.ZeroLengthPacketUnexpected(header.FirstByte));
        }
    }

    /// <summary>
    /// Handles a packet that has a body according to the state the session is in, and
    /// returns the next state.
    /// </summary>
    private async ValueTask<SessionState> ReadPacketAsync(
        SessionState state,
        MqttFixedHeader header,
        CurlUrl url,
        ReadOnlyMemory<byte>? postData)
    {
        ReportDoingStateUnlessFirst(state);
        return state switch
        {
            SessionState.AwaitingConnack => await AcceptConnackAsync(header, url, postData).ConfigureAwait(false),
            _ => await ReceivePublishOrSubackAsync(header).ConfigureAwait(false),
        };
    }

    /// <summary>
    /// Reports the <c>mqtt_doing</c> line of the run that handles a body in
    /// <paramref name="state" />; curl's <c>MQTT_FIRST</c> handles none, so its line is the
    /// one before the next fixed header.
    /// </summary>
    private void ReportDoingStateUnlessFirst(SessionState state)
    {
        int number = state switch
        {
            SessionState.AwaitingConnack => 2,
            SessionState.AwaitingSuback => 3,
            _ => 5,
        };
        if (number != FirstState)
        {
            ReportDoingState(number);
        }
    }

    private void ReportDoingState(int state) => events.ReportInfo(MqttTransferMessages.DoingState(state));

    /// <summary>
    /// Checks the CONNACK, then either publishes and disconnects, ending the transfer, or
    /// subscribes and awaits the SUBACK.
    /// </summary>
    private async ValueTask<SessionState> AcceptConnackAsync(
        MqttFixedHeader header,
        CurlUrl url,
        ReadOnlyMemory<byte>? postData)
    {
        await VerifyConnackAsync(header).ConfigureAwait(false);
        if (refusesPublish)
        {
            throw new MqttTransferException(CurlExitCode.BadFunctionArgument, MqttTransferMessages.NothingToPublish);
        }

        byte[] topic = MqttTopic.Decode(url);
        if (postData is { } payload)
        {
            byte[] publish = MqttPackets.BuildPublish(topic, payload);
            log.Publishing(topic, payload.Length);
            await SendAsync(publish).ConfigureAwait(false);
            await SendAsync(MqttPackets.BuildDisconnect()).ConfigureAwait(false);
            log.PublishDone();
            return SessionState.Done;
        }

        log.Subscribing(topic);
        await SendAsync(MqttPackets.BuildSubscribe(topic)).ConfigureAwait(false);
        return SessionState.AwaitingSuback;
    }

    private async ValueTask<SessionState> ReceivePublishOrSubackAsync(MqttFixedHeader header)
    {
        switch (header.PacketType)
        {
            case MqttPackets.PublishType:
                await WritePublishAsync(header).ConfigureAwait(false);
                break;
            case MqttPackets.SubackType:
                await VerifySubackAsync(header).ConfigureAwait(false);
                break;
            default:
                throw new MqttTransferException(CurlExitCode.WeirdServerReply, MqttTransferMessages.WeirdServerReply);
        }

        return SessionState.AwaitingPublish;
    }

    /// <summary>
    /// Checks the CONNACK as curl 8.24.0's <c>mqtt_verify_connack</c> does: its first byte is
    /// exactly <c>0x20</c>, its length 2 and its two bytes 0.
    /// </summary>
    private async ValueTask VerifyConnackAsync(MqttFixedHeader header)
    {
        if (header.FirstByte != MqttPackets.ConnackType)
        {
            throw new MqttTransferException(
                CurlExitCode.WeirdServerReply,
                MqttTransferMessages.ConnackTypeUnexpected(header.FirstByte));
        }

        if (header.RemainingLength != 2)
        {
            throw new MqttTransferException(
                CurlExitCode.WeirdServerReply,
                MqttTransferMessages.ConnackLengthUnexpected(header.RemainingLength));
        }

        byte[] body = await reader.ReadBodyAsync(2, CurlExitCode.RecvError, MqttTransferMessages.ReceiveFailed)
            .ConfigureAwait(false);
        events.ReportResponseHeader(body);
        log.ConnackReceived(body[1]);
        if (body[0] != 0 || body[1] != 0)
        {
            throw new MqttTransferException(
                CurlExitCode.WeirdServerReply,
                MqttTransferMessages.ConnackRefused(body[0], body[1]));
        }
    }

    private async ValueTask VerifySubackAsync(MqttFixedHeader header)
    {
        if (header.RemainingLength != 3)
        {
            throw new MqttTransferException(
                CurlExitCode.WeirdServerReply,
                MqttTransferMessages.SubackLengthUnexpected(header.RemainingLength));
        }

        byte[] body = await reader.ReadBodyAsync(3, CurlExitCode.RecvError, MqttTransferMessages.ReceiveFailed)
            .ConfigureAwait(false);
        events.ReportResponseHeader(body);
        if (!AcknowledgesSubscribe(body))
        {
            throw new MqttTransferException(CurlExitCode.WeirdServerReply, MqttTransferMessages.WeirdServerReply);
        }

        log.SubscribeDone();
    }

    /// <summary>
    /// Whether a SUBACK body names curl's one packet identifier and grants QoS 0.
    /// </summary>
    private static bool AcknowledgesSubscribe(byte[] body) =>
        body[0] == 0x00 && body[1] == MqttPackets.SubscribePacketIdentifier && body[2] == 0x00;

    /// <summary>
    /// Writes a PUBLISH body as it arrives, in the runs curl 8.21.0's
    /// <c>mqtt_read_publish</c> makes (measured, BL-1434, BL-1442): each run after the first
    /// writes <c>mqtt_doing: state [6]</c>, then either finds nothing waiting, writes
    /// <c>EEEE AAAAGAIN</c> and ends once the server's next bytes arrive, or reads what is
    /// waiting, up to <see cref="OutputWriteSize" /> bytes, and writes it.
    /// </summary>
    private async ValueTask WritePublishAsync(MqttFixedHeader header)
    {
        publishLength = header.RemainingLength;
        bytesWrittenBeforePublish = BytesWritten;
        events.ReportInfo(MqttTransferMessages.RemainingLength(header.RemainingLength));
        if (maxFileSize is > 0 and long limit && header.RemainingLength > limit)
        {
            throw new MqttTransferException(CurlExitCode.FilesizeExceeded, MqttTransferMessages.MaximumFileSizeExceeded);
        }

        int left = header.RemainingLength;
        for (bool firstRun = true; left > 0; firstRun = false)
        {
            if (!firstRun)
            {
                await WaitForPublishBytesAsync().ConfigureAwait(false);
                ReportDoingState(PublishRemainState);
            }

            left -= await RunPublishReadAsync(Math.Min(OutputWriteSize, left)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Waits for the server's next bytes, writing for each second they do not arrive the two lines
    /// of the run curl's transfer loop makes then, which finds nothing to read.
    /// </summary>
    private async ValueTask WaitForPublishBytesAsync()
    {
        Task next = reader.WhenNextByteReadyAsync();
        while (!next.IsCompleted)
        {
            using CancellationTokenSource stopTimer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (!await CompletesWithinAsync(next, IdleRunInterval, stopTimer).ConfigureAwait(false))
            {
                ReportDoingState(PublishRemainState);
                events.ReportInfo(MqttTransferMessages.ReadMustWait);
            }
        }
    }

    /// <summary>
    /// One run of curl's <c>MQTT_PUB_REMAIN</c> state: writes the waiting bytes, or curl's
    /// <c>EEEE AAAAGAIN</c> when nothing is waiting.
    /// </summary>
    /// <param name="maximum">The most bytes the run may read.</param>
    /// <returns>How many bytes the run wrote; 0 when nothing was waiting.</returns>
    /// <exception cref="MqttTransferException">The server closed first (exit 18).</exception>
    private async ValueTask<int> RunPublishReadAsync(int maximum)
    {
        if (!reader.IsNextByteReady())
        {
            events.ReportInfo(MqttTransferMessages.ReadMustWait);
            return 0;
        }

        byte[] waiting = await ReadWaitingBytesAsync(maximum).ConfigureAwait(false);
        if (waiting.Length == 0)
        {
            events.ReportInfo(MqttTransferMessages.ServerDisconnected);
            throw new MqttTransferException(CurlExitCode.PartialFile, MqttTransferMessages.PartialFile);
        }

        await WriteOutputSliceAsync(waiting).ConfigureAwait(false);
        return waiting.Length;
    }

    /// <summary>
    /// Reads every byte that can be read without waiting, up to <paramref name="maximum" />,
    /// as one socket read of curl's takes all the socket holds; the first byte is ready.
    /// </summary>
    /// <returns>The bytes; empty when the server has closed.</returns>
    private async ValueTask<byte[]> ReadWaitingBytesAsync(int maximum)
    {
        byte[] waiting = new byte[maximum];
        int filled = 0;
        while (filled == 0 || (filled < maximum && reader.IsNextByteReady()))
        {
            ReadOnlyMemory<byte> chunk = await reader.ReadChunkAsync(maximum - filled).ConfigureAwait(false);
            if (chunk.IsEmpty)
            {
                break;
            }

            chunk.CopyTo(waiting.AsMemory(filled));
            filled += chunk.Length;
        }

        return waiting[..filled];
    }
    /// <summary>
    /// Writes one slice, reporting a failure with how many of its bytes the output accepted:
    /// <see cref="OutputWriteFailedException.BytesAccepted" /> when the output reported it,
    /// and 0 for any other <see cref="IOException" />.
    /// </summary>
    private async ValueTask WriteOutputSliceAsync(ReadOnlyMemory<byte> slice)
    {
        FirstByteReceived ??= timeProvider.GetTimestamp();
        events.ReportDataReceived(slice.Span);
        if (noBody)
        {
            throw new MqttTransferException(CurlExitCode.WeirdServerReply, MqttTransferMessages.WeirdServerReply);
        }

        try
        {
            await output.WriteAsync(slice, cancellationToken).ConfigureAwait(false);
        }
        catch (OutputWriteFailedException failure)
        {
            throw new MqttTransferException(
                CurlExitCode.WriteError,
                MqttTransferMessages.OutputWriteFailed(slice.Length, failure.BytesAccepted));
        }
        catch (IOException)
        {
            throw new MqttTransferException(
                CurlExitCode.WriteError,
                MqttTransferMessages.OutputWriteFailed(slice.Length, 0));
        }

        BytesWritten += slice.Length;
        ExpectedTotal = publishLength;
        PublishBytesWritten = BytesWritten - bytesWrittenBeforePublish;
        progress.ReportDownloaded(BytesWritten, publishLength);
    }

    /// <summary>
    /// Sends one packet; a send that fails ends the session with exit 55 and curl's text,
    /// <see cref="CurlSocketErrorText.SendFailure(IOException)" />'s <c>Send failure: &lt;words&gt;</c>
    /// for a socket error and <see cref="MqttTransferMessages.SendFailed" /> otherwise.
    /// </summary>
    /// <param name="packet">The packet to send.</param>
    /// <param name="failureLine">
    /// The <c>-v</c> line <c>lib/mqtt.c</c> writes when this packet cannot be sent, or
    /// <see langword="null" /> for none.
    /// </param>
    private async ValueTask SendAsync(byte[] packet, string? failureLine = null)
    {
        log.PacketSent(packet);
        events.ReportRequestHeader(packet);
        try
        {
            await connection.WriteAsync(packet, cancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
            BytesSent += packet.Length;
        }
        catch (IOException failure)
        {
            throw new MqttTransferException(
                CurlExitCode.SendError,
                CurlSocketErrorText.SendFailure(failure) ?? MqttTransferMessages.SendFailed)
            {
                FollowingLine = failureLine,
            };
        }
    }

    /// <summary>
    /// Where the session stands between packets, after curl 8.21.0's <c>mqttstate</c> and
    /// the <c>nextstate</c> it keeps while reading a fixed header.
    /// </summary>
    private enum SessionState
    {
        /// <summary>The CONNECT is sent; the next packet with a body must be the CONNACK.</summary>
        AwaitingConnack,

        /// <summary>
        /// The SUBSCRIBE is sent (curl's <c>MQTT_SUBACK</c>): the next packet with a body
        /// must be a PUBLISH or a SUBACK.
        /// </summary>
        AwaitingSuback,

        /// <summary>
        /// Subscribed (curl's <c>MQTT_PUBWAIT</c>): the next packet with a body must be a
        /// PUBLISH or a SUBACK, as in <see cref="AwaitingSuback" />.
        /// </summary>
        AwaitingPublish,

        /// <summary>The transfer has ended successfully.</summary>
        Done,
    }
}
