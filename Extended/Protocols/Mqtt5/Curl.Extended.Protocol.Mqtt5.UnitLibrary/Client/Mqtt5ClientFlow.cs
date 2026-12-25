using System.Runtime.ExceptionServices;
using Curl.Extended.Protocol.Mqtt5.Packets;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Mqtt5.Client;

/// <summary>
/// curl's <c>mqtt://</c> flow in MQTT 5 over any byte transport: CONNECT and CONNACK, then with a body a QoS 1 PUBLISH, its PUBACK
/// (a failure reason code ends the transfer, EXT-194) and DISCONNECT, otherwise SUBSCRIBE, SUBACK and each PUBLISH payload written to the output, a QoS 1 PUBLISH answered with
/// PUBACK and a QoS 2 one with PUBREC and its PUBREL with PUBCOMP (ADR-1199), until the server sends
/// DISCONNECT. A failure reason code ends the transfer as ADR-1049 maps it. While it waits for messages it sends a
/// PINGREQ every half of the Server Keep Alive a CONNACK returns, on <paramref name="timeProvider"/>, and closes with
/// DISCONNECT 0x8D Keep Alive timeout when the next one falls due with the last unanswered (ADR-1199).
/// </summary>
internal sealed class Mqtt5ClientFlow(IConnection transport, Stream output, ITransferProgress progress, TimeProvider timeProvider, CancellationToken cancellationToken)
{
    /// <summary>The packet identifier of the one SUBSCRIBE the flow sends.</summary>
    internal const ushort SubscribePacketIdentifier = 1;

    /// <summary>The packet identifier of the one QoS 1 PUBLISH the flow sends (EXT-194).</summary>
    internal const ushort PublishPacketIdentifier = 1;

    private readonly Mqtt5PacketChannel channel = new(transport, cancellationToken);

    /// <summary>Whether the last PINGREQ sent has had no PINGRESP yet.</summary>
    private bool pingUnanswered;

    /// <summary>The payload bytes written to the output so far.</summary>
    internal long BytesWritten { get; private set; }

    /// <summary>The payload bytes sent in a PUBLISH: 0 until that packet is written, so a publish the client refused before sending reports none (BL-6715, ADR-1610).</summary>
    internal long PayloadBytesSent { get; private set; }

    /// <summary>Runs the flow: publishes <paramref name="payload"/> to <paramref name="topic"/>, or subscribes to it when there is none.</summary>
    internal async ValueTask RunAsync(Mqtt5Connect connect, string topic, ReadOnlyMemory<byte>? payload)
    {
        Mqtt5ClientException fault;
        Mqtt5ReasonCode reasonCode;
        try
        {
            await ExchangeAsync(connect, topic, payload).ConfigureAwait(false);
            return;
        }
        catch (Mqtt5ClientException failure) when (failure.DisconnectReasonCode is { } code)
        {
            fault = failure;
            reasonCode = code;
        }

        await SendClosingDisconnectAsync(reasonCode).ConfigureAwait(false);
        ExceptionDispatchInfo.Throw(fault);
    }

    /// <summary>
    /// Sends the DISCONNECT that answers a Malformed Packet or a Protocol Error before the connection closes (section
    /// 4.13.1, ADR-1201). It is best effort: a failed send leaves the transfer ending with the original failure.
    /// </summary>
    private async ValueTask SendClosingDisconnectAsync(Mqtt5ReasonCode reasonCode)
    {
        try
        {
            await channel.SendAsync(new Mqtt5Disconnect { ReasonCode = reasonCode }).ConfigureAwait(false);
        }
        catch (Mqtt5ClientException)
        {
            // The original failure is the one the transfer reports.
        }
    }

    private async ValueTask ExchangeAsync(Mqtt5Connect connect, string topic, ReadOnlyMemory<byte>? payload)
    {
        Mqtt5Packet publishOrSubscribe = BuildPublishOrSubscribe(topic, payload);
        await channel.SendAsync(connect).ConfigureAwait(false);
        var connAck = (Mqtt5ConnAck)await ReceiveAsync(Mqtt5PacketType.ConnAck).ConfigureAwait(false);
        ThrowIfLoginRefused(connAck.ReasonCode);
        ThrowIfFailure("CONNACK", connAck.ReasonCode);
        ThrowIfSessionPresent(connAck);
        publishOrSubscribe = WithinMaximumQualityOfService(publishOrSubscribe, connAck);
        ThrowIfOverMaximumPacketSize(publishOrSubscribe, connAck);
        await channel.SendAsync(publishOrSubscribe).ConfigureAwait(false);
        if (publishOrSubscribe is Mqtt5Publish publish)
        {
            PayloadBytesSent = publish.Payload.Length;
            await FinishPublishAsync(publish).ConfigureAwait(false);
            return;
        }

        var subAck = (Mqtt5SubscriptionAcknowledgement)await ReceiveAsync(Mqtt5PacketType.SubAck).ConfigureAwait(false);
        foreach (Mqtt5ReasonCode reasonCode in subAck.ReasonCodes)
        {
            ThrowIfFailure("SUBACK", reasonCode);
        }

        await WritePublishedUntilDisconnectAsync(PingIntervalOf(connAck)).ConfigureAwait(false);
    }

    /// <summary>
    /// Waits for the PUBACK of a QoS 1 <paramref name="publish"/> and ends the transfer on a failure reason code, so a
    /// refused publish is not lost silently (EXT-194), then sends DISCONNECT. A QoS 0 publish has no PUBACK to wait for.
    /// </summary>
    private async ValueTask FinishPublishAsync(Mqtt5Publish publish)
    {
        if (publish.QualityOfService == Mqtt5QualityOfService.AtLeastOnce)
        {
            var pubAck = (Mqtt5PublishResponse)await ReceiveAsync(Mqtt5PacketType.PubAck).ConfigureAwait(false);
            ThrowIfFailure("PUBACK", pubAck.ReasonCode);
        }

        await channel.SendAsync(new Mqtt5Disconnect { ReasonCode = Mqtt5ReasonCode.NormalDisconnection }).ConfigureAwait(false);
    }

    /// <summary>
    /// Gives a PUBLISH at QoS 0 when <paramref name="connAck"/> returns Maximum QoS 0, since the client sends no QoS above
    /// it (MQTT-3.2.2-11); any other packet, and a PUBLISH under a higher maximum, goes as it is.
    /// </summary>
    private static Mqtt5Packet WithinMaximumQualityOfService(Mqtt5Packet packet, Mqtt5ConnAck connAck) =>
        packet is Mqtt5Publish publish
        && connAck.Properties.FirstOrDefault(property => property.Identifier == Mqtt5PropertyIdentifier.MaximumQos) is { IntegerValue: 0 }
            ? new Mqtt5Publish { TopicName = publish.TopicName, Payload = publish.Payload }
            : packet;

    /// <summary>Half the Server Keep Alive <paramref name="connAck"/> returns, or none when it returns none or 0.</summary>
    internal static TimeSpan? PingIntervalOf(Mqtt5ConnAck connAck) =>
        connAck.Properties.FirstOrDefault(property => property.Identifier == Mqtt5PropertyIdentifier.ServerKeepAlive) is { IntegerValue: > 0 } serverKeepAlive
            ? TimeSpan.FromSeconds(serverKeepAlive.IntegerValue) / 2
            : null;

    private static Mqtt5Packet BuildPublishOrSubscribe(string topic, ReadOnlyMemory<byte>? payload)
    {
        try
        {
            Mqtt5Packet packet = payload is { } data
                ? new Mqtt5Publish { TopicName = topic, QualityOfService = Mqtt5QualityOfService.AtLeastOnce, PacketIdentifier = PublishPacketIdentifier, Payload = data.ToArray() }
                : new Mqtt5Subscribe { PacketIdentifier = SubscribePacketIdentifier, Subscriptions = [new Mqtt5Subscription { TopicFilter = topic }] };
            Mqtt5Topics.ValidateTopicFilter(topic);
            packet.ToBytes();
            return packet;
        }
        catch (Mqtt5MalformedPacketException invalid)
        {
            throw new Mqtt5ClientException(CurlExitCode.UrlMalformat, Mqtt5ClientMessages.TopicInvalid(invalid.Message));
        }
    }

    /// <summary>
    /// Ends the transfer before <paramref name="packet"/> is sent when it is larger than the Maximum Packet Size
    /// <paramref name="connAck"/> returns, since the client sends no packet over it (MQTT-3.2.2-15, ADR-1193).
    /// </summary>
    private static void ThrowIfOverMaximumPacketSize(Mqtt5Packet packet, Mqtt5ConnAck connAck)
    {
        int size = packet.ToBytes().Length;
        if (connAck.Properties.FirstOrDefault(property => property.Identifier == Mqtt5PropertyIdentifier.MaximumPacketSize) is { } maximum && size > maximum.IntegerValue)
        {
            string packetName = packet is Mqtt5Publish ? "PUBLISH" : "SUBSCRIBE";
            throw new Mqtt5ClientException(CurlExitCode.SendError, Mqtt5ClientMessages.OverMaximumPacketSize(packetName, size, maximum.IntegerValue));
        }
    }

    /// <summary>Ends the transfer when <paramref name="connAck"/> resumes a session: curl sends Clean Start and keeps no Session State (MQTT-3.2.2-4, ADR-1193).</summary>
    private static void ThrowIfSessionPresent(Mqtt5ConnAck connAck)
    {
        if (connAck.SessionPresent)
        {
            throw new Mqtt5ClientException(CurlExitCode.WeirdServerReply, Mqtt5ClientMessages.SessionPresentOnCleanStart);
        }
    }

    /// <summary>Ends the transfer with exit 67 when a CONNACK refuses the login with 0x86 or 0x87 (ADR-1251, superseding ADR-1049 for these two).</summary>
    private static void ThrowIfLoginRefused(Mqtt5ReasonCode reasonCode)
    {
        if (reasonCode is Mqtt5ReasonCode.BadUserNameOrPassword or Mqtt5ReasonCode.NotAuthorized)
        {
            throw new Mqtt5ClientException(CurlExitCode.LoginDenied, Mqtt5ClientMessages.Refused("CONNACK", reasonCode));
        }
    }

    private static void ThrowIfFailure(string packetName, Mqtt5ReasonCode reasonCode)
    {
        if (Mqtt5ReasonCodes.IsFailure(reasonCode))
        {
            throw new Mqtt5ClientException(CurlExitCode.WeirdServerReply, Mqtt5ClientMessages.Refused(packetName, reasonCode));
        }
    }

    private async ValueTask<Mqtt5Packet> ReceiveAsync(Mqtt5PacketType expected)
    {
        Mqtt5Packet packet = await channel.ReceiveAsync().ConfigureAwait(false);
        return packet.PacketType == expected
            ? packet
            : throw new Mqtt5ClientException(CurlExitCode.WeirdServerReply, Mqtt5ClientMessages.WeirdServerReply, Mqtt5ReasonCode.ProtocolError);
    }

    /// <summary>
    /// Writes each PUBLISH until a DISCONNECT, sending a PINGREQ each time <paramref name="pingInterval"/> passes since the
    /// last one whatever the server sends meanwhile, since Keep Alive counts only what the client sends. The pending
    /// ping delay is cancelled once the DISCONNECT arrives.
    /// </summary>
    private async ValueTask WritePublishedUntilDisconnectAsync(TimeSpan? pingInterval)
    {
        using CancellationTokenSource stopPings = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task<Mqtt5Packet> receive = channel.ReceiveAsync().AsTask();
        Task ping = DelayUntilNextPing(pingInterval, stopPings.Token);
        while (true)
        {
            if (await Task.WhenAny(receive, ping).ConfigureAwait(false) == ping)
            {
                await ping.ConfigureAwait(false);
                ThrowIfPingUnanswered();
                pingUnanswered = true;
                await channel.SendAsync(new Mqtt5Ping(Mqtt5PacketType.PingReq)).ConfigureAwait(false);
                ping = DelayUntilNextPing(pingInterval, stopPings.Token);
            }
            else if (await WriteSubscribedPacketAsync(await receive.ConfigureAwait(false)).ConfigureAwait(false))
            {
                await stopPings.CancelAsync().ConfigureAwait(false);
                return;
            }
            else
            {
                receive = channel.ReceiveAsync().AsTask();
            }
        }
    }

    /// <summary>
    /// Refuses to go on when the next PINGREQ falls due with the last one still unanswered: one ping interval is the
    /// reasonable time a PINGRESP gets (MQTT5-3.1.2.10-1), so the connection closes with DISCONNECT 0x8D Keep Alive
    /// timeout and exit 8 (ADR-1199).
    /// </summary>
    private void ThrowIfPingUnanswered()
    {
        if (pingUnanswered)
        {
            throw new Mqtt5ClientException(CurlExitCode.WeirdServerReply, Mqtt5ClientMessages.WeirdServerReply, Mqtt5ReasonCode.KeepAliveTimeout);
        }
    }

    private ValueTask AcceptPingResponseAsync()
    {
        pingUnanswered = false;
        return ValueTask.CompletedTask;
    }

    private Task DelayUntilNextPing(TimeSpan? pingInterval, CancellationToken stopPings) =>
        Task.Delay(pingInterval ?? Timeout.InfiniteTimeSpan, timeProvider, stopPings);

    /// <summary>
    /// Writes a PUBLISH's payload and acknowledges it by its QoS, answers a PUBREL with PUBCOMP and accepts a PINGRESP;
    /// returns whether the packet was the closing DISCONNECT (ADR-1199).
    /// </summary>
    private async ValueTask<bool> WriteSubscribedPacketAsync(Mqtt5Packet packet)
    {
        switch (packet)
        {
            case Mqtt5Publish publish:
                ThrowIfTopicAlias(publish);
                await WriteOutputAsync(publish).ConfigureAwait(false);
                await AcknowledgeAsync(publish).ConfigureAwait(false);
                return false;
            case Mqtt5Disconnect disconnect:
                ThrowIfFailure("DISCONNECT", disconnect.ReasonCode);
                return true;
            default:
                await AnswerReleaseOrAcceptPingResponseAsync(packet).ConfigureAwait(false);
                return false;
        }
    }

    /// <summary>
    /// Refuses a PUBLISH carrying a Topic Alias: curl's CONNECT sends no Topic Alias Maximum, so the server may send none
    /// (MQTT5-3.3.2.3.4-1). It is answered by DISCONNECT 0x94 Topic Alias invalid and exit 8, nothing of it written (ADR-1199).
    /// </summary>
    private static void ThrowIfTopicAlias(Mqtt5Publish publish)
    {
        if (publish.Properties.Any(property => property.Identifier == Mqtt5PropertyIdentifier.TopicAlias))
        {
            throw new Mqtt5ClientException(
                CurlExitCode.WeirdServerReply,
                Mqtt5ClientMessages.MalformedPacket("PUBLISH has a Topic Alias above the Topic Alias Maximum 0."),
                Mqtt5ReasonCode.TopicAliasInvalid);
        }
    }

    /// <summary>Answers a PUBREL with PUBCOMP (MQTT-4.3.3-11) and accepts a PINGRESP; any other packet is a Protocol Error.</summary>
    private ValueTask AnswerReleaseOrAcceptPingResponseAsync(Mqtt5Packet packet) => packet switch
    {
        Mqtt5PublishResponse { PacketType: Mqtt5PacketType.PubRel } release => SendPublishResponseAsync(Mqtt5PacketType.PubComp, release.PacketIdentifier),
        Mqtt5Ping { PacketType: Mqtt5PacketType.PingResp } => AcceptPingResponseAsync(),
        _ => throw new Mqtt5ClientException(CurlExitCode.WeirdServerReply, Mqtt5ClientMessages.WeirdServerReply, Mqtt5ReasonCode.ProtocolError),
    };

    /// <summary>
    /// Answers a QoS 1 PUBLISH with PUBACK and a QoS 2 PUBLISH with PUBREC, in the short form: Reason Code Success and no
    /// properties (MQTT-4.3.2-4, MQTT-4.3.3-8, MQTT-4.6.0-2). A QoS 0 PUBLISH is not acknowledged.
    /// </summary>
    private ValueTask AcknowledgeAsync(Mqtt5Publish publish) => publish.QualityOfService switch
    {
        Mqtt5QualityOfService.AtLeastOnce => SendPublishResponseAsync(Mqtt5PacketType.PubAck, publish.PacketIdentifier),
        Mqtt5QualityOfService.ExactlyOnce => SendPublishResponseAsync(Mqtt5PacketType.PubRec, publish.PacketIdentifier),
        _ => ValueTask.CompletedTask,
    };

    private ValueTask SendPublishResponseAsync(Mqtt5PacketType packetType, ushort packetIdentifier) =>
        channel.SendAsync(new Mqtt5PublishResponse(packetType) { PacketIdentifier = packetIdentifier, ReasonCode = Mqtt5ReasonCode.Success });

    /// <summary>
    /// Writes a PUBLISH's payload to the output. One to be acknowledged (QoS 1 or 2) is confirmed delivered first
    /// (ADR-1688). One that is not retained is declared unrepeatable, since a new subscription is not sent it again, so
    /// <c>--retry</c> keeps it; a retained one is sent again (ADR-1692).
    /// </summary>
    private async ValueTask WriteOutputAsync(Mqtt5Publish publish)
    {
        byte[] payload = publish.Payload;
        try
        {
            await output.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
            if (publish.QualityOfService != Mqtt5QualityOfService.AtMostOnce)
            {
                // A loss the output would report only at the transfer's end must show before PUBACK or PUBREC.
                await OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(output, cancellationToken).ConfigureAwait(false);
            }

            if (!publish.Retain)
            {
                await UnrepeatableOutput.FlushDeclaringUnrepeatableAsync(output, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (IOException)
        {
            throw new Mqtt5ClientException(CurlExitCode.WriteError, Mqtt5ClientMessages.OutputWriteFailed(payload.Length));
        }

        BytesWritten += payload.Length;
        progress.ReportDownloaded(BytesWritten, null);
    }
}
