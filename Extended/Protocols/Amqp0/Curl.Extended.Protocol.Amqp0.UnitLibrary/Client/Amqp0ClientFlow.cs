using System.Net;
using Curl.Extended.Protocol.Amqp0.Methods;
using Curl.Extended.Protocol.Amqp0.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Amqp0.Client;

/// <summary>
/// The AMQP 0-9-1 client flow over any byte transport (ADR-1060): the protocol header, connection.start-ok with the first of PLAIN, ANONYMOUS and AMQPLAIN the server offers (ADR-1312),
/// tune-ok, connection.open of the virtual host, channel 1, a passive queue.declare (a 404 reopens the channel and declares the queue durable), then with a body basic.publish to the
/// default exchange and otherwise one basic.get with no-ack false, the body written and then acknowledged with basic.ack, or rejected with requeue when the write fails (EXT-204), and channel.close and connection.close at the end. A
/// connection.close or channel.close from the server ends the transfer naming its reply code and text; a connection.close that answers connection.start-ok, whatever its reply code, is a refused login (exit 67). A basic.return
/// the server sends is read with its returned message and skipped: nothing is written and the transfer goes on (ADR-1198).
/// A publish is made in confirm mode (confirm.select first) and waits for the broker's basic.ack; a basic.nack ends the transfer with exit 55 (ADR-1568).
/// A channel.flow is answered with channel.flow-ok carrying the same active bit, and after an active 0 the publish waits
/// for a channel.flow with active 1 before it sends content (ADR-1200).
/// </summary>
internal sealed class Amqp0ClientFlow(IConnection transport, Stream output, ITransferProgress progress, CancellationToken cancellationToken)
{
    /// <summary>The one channel the flow opens.</summary>
    internal const ushort ChannelNumber = 1;

    /// <summary>The channel-max the client offers; the smaller of it and the server's is taken.</summary>
    internal const ushort ClientChannelMax = 2047;

    /// <summary>The frame-max the client offers; the smaller of it and the server's is taken.</summary>
    internal const uint ClientFrameMax = 131072;

    /// <summary>The user name and password sent when <c>--user</c> is not given, RabbitMQ's defaults.</summary>
    internal const string DefaultCredential = "guest";

    private const string PlainMechanism = "PLAIN";

    private const string Locale = "en_US";

    private const ushort ReplySuccess = 200;

    private const ushort AccessRefused = 403;

    private const ushort NotFound = 404;

    private const ushort BasicClassId = 60;

    private readonly Amqp0FrameChannel channel = new(transport, cancellationToken);

    /// <summary>Whether the broker lets the client send content: true until a channel.flow with active 0 (section 1.5.2.3).</summary>
    private bool flowActive = true;

    /// <summary>Whether connection.start-ok is sent and its answer, the tune, not yet received: a connection.close then refuses the login, whatever its reply code (RabbitMQ answers a wrong password 403, Qpid 530).</summary>
    private bool awaitingLogin;

    /// <summary>The body bytes written to the output so far.</summary>
    internal long BytesWritten { get; private set; }

    /// <summary>The body bytes sent to the broker so far: the published body once basic.publish and its content are sent, even when the broker then refuses it (BL-6669).</summary>
    internal long BodyBytesSent { get; private set; }

    /// <summary>The properties every published message carries: delivery-mode 2, persistent, so a message the broker confirmed survives its restart (EXT-196).</summary>
    internal static Amqp0BasicProperties PersistentMessage { get; } = new() { DeliveryMode = 2 };

    /// <summary>The client-properties connection.start-ok sends: the product, and the capability to hear why a login failed.</summary>
    internal static Amqp0FieldTable ClientProperties { get; } = new(
    [
        new("product", Amqp0FieldValue.LongString("curl")),
        new("capabilities", Amqp0FieldValue.Table(new([new("authentication_failure_close", Amqp0FieldValue.Boolean(true))]))),
    ]);

    /// <summary>Runs the flow on <paramref name="queue"/>: publishes <paramref name="body"/>, or gets one message when there is none.</summary>
    internal async ValueTask RunAsync(Amqp0UrlQueue queue, NetworkCredential? credentials, ReadOnlyMemory<byte>? body)
    {
        try
        {
            await OpenConnectionAsync(queue.VirtualHost, credentials).ConfigureAwait(false);
            await CallAsync<Amqp0ChannelOpenOk>(new Amqp0ChannelOpen(), ChannelNumber).ConfigureAwait(false);
            await DeclareQueueAsync(queue.Queue).ConfigureAwait(false);
            await (body is { } data ? PublishAsync(queue.Queue, data) : GetAsync(queue.Queue)).ConfigureAwait(false);
            await CallAsync<Amqp0ChannelCloseOk>(new Amqp0ChannelClose(ReplySuccess, "Goodbye", 0, 0), ChannelNumber).ConfigureAwait(false);
            await CallAsync<Amqp0ConnectionCloseOk>(new Amqp0ConnectionClose(ReplySuccess, "Goodbye", 0, 0), 0).ConfigureAwait(false);
        }
        catch (Amqp0WireFormatException malformed)
        {
            await SendCloseBestEffortAsync(new Amqp0ConnectionClose((ushort)malformed.ReplyCode, malformed.ReplyCode.ToString(), 0, 0).ToFrame(0)).ConfigureAwait(false);
            throw new Amqp0ClientException(CurlExitCode.WeirdServerReply, Amqp0ClientMessages.MalformedFrame((ushort)malformed.ReplyCode, malformed.Message));
        }
    }

    /// <summary>The smaller of the server's and the client's limit, where the server's 0 means it sets none.</summary>
    internal static uint Negotiate(uint server, uint client) => server == 0 ? client : Math.Min(server, client);

    private async ValueTask OpenConnectionAsync(string virtualHost, NetworkCredential? credentials)
    {
        await channel.SendProtocolHeaderAsync().ConfigureAwait(false);
        var start = await ReceiveMethodAsync<Amqp0ConnectionStart>().ConfigureAwait(false);
        var mechanism = Amqp0Mechanism.Choose(start.Mechanisms, credentials)
            ?? throw new Amqp0ClientException(CurlExitCode.LoginDenied, Amqp0ClientMessages.NoUsableMechanism(start.Mechanisms));

        awaitingLogin = true;
        var tune = await CallAsync<Amqp0ConnectionTune>(new Amqp0ConnectionStartOk(ClientProperties, mechanism.Name, mechanism.Response, Locale), 0).ConfigureAwait(false);
        awaitingLogin = false;
        uint frameMax = Negotiate(tune.FrameMax, ClientFrameMax);
        await channel.SendAsync(new Amqp0ConnectionTuneOk((ushort)Negotiate(tune.ChannelMax, ClientChannelMax), frameMax, 0).ToFrame(0)).ConfigureAwait(false);
        channel.FrameMax = frameMax;
        await CallAsync<Amqp0ConnectionOpenOk>(new Amqp0ConnectionOpen(virtualHost), 0).ConfigureAwait(false);
    }

    /// <summary>Declares passively first so an existing queue is used as it is whatever its arguments; only a 404 (not-found), which
    /// closes the channel, is answered with channel.close-ok, a new channel.open and a durable declare (ADR-1284).</summary>
    private async ValueTask DeclareQueueAsync(string queue)
    {
        await channel.SendAsync(new Amqp0QueueDeclare(queue) { Passive = true }.ToFrame(ChannelNumber)).ConfigureAwait(false);
        Amqp0Method? reply;
        while ((reply = await ReceiveAnsweringUnaskedAsync().ConfigureAwait(false)) is null)
        {
        }

        if (reply is Amqp0ChannelClose { ReplyCode: NotFound })
        {
            await channel.SendAsync(new Amqp0ChannelCloseOk().ToFrame(ChannelNumber)).ConfigureAwait(false);
            await CallAsync<Amqp0ChannelOpenOk>(new Amqp0ChannelOpen(), ChannelNumber).ConfigureAwait(false);
            await CallAsync<Amqp0QueueDeclareOk>(new Amqp0QueueDeclare(queue) { Durable = true }, ChannelNumber).ConfigureAwait(false);
            return;
        }

        await ThrowIfClosedByServerAsync(reply).ConfigureAwait(false);
        _ = reply as Amqp0QueueDeclareOk ?? throw Unexpected(reply);
    }

    private async ValueTask PublishAsync(string queue, ReadOnlyMemory<byte> body)
    {
        await WaitUntilFlowIsActiveAsync().ConfigureAwait(false);
        await CallAsync<Amqp0ConfirmSelectOk>(new Amqp0ConfirmSelect(), ChannelNumber).ConfigureAwait(false);
        await channel.SendAsync(
            [
                new Amqp0BasicPublish(string.Empty, queue).ToFrame(ChannelNumber),
                .. Amqp0Content.ToFrames(ChannelNumber, BasicClassId, PersistentMessage, body, channel.FrameMax),
            ]).ConfigureAwait(false);
        BodyBytesSent = body.Length;
        await WaitForConfirmAsync().ConfigureAwait(false);
        progress.ReportUploaded(body.Length, body.Length);
    }

    /// <summary>Waits for the broker's verdict on the one message published in confirm mode, whose delivery tag is 1: basic.ack
    /// ends the wait, basic.nack is a refused publish (exit 55, ADR-1568). A verdict for another tag is skipped unless it is
    /// <c>multiple</c>, which covers tag 1.</summary>
    private async ValueTask WaitForConfirmAsync()
    {
        while (true)
        {
            switch (await ReceiveMethodAsync<Amqp0Method>().ConfigureAwait(false))
            {
                case Amqp0BasicAck ack when ack.DeliveryTag == 1 || ack.Multiple:
                    return;
                case Amqp0BasicNack nack when nack.DeliveryTag == 1 || nack.Multiple:
                    throw new Amqp0ClientException(CurlExitCode.SendError, Amqp0ClientMessages.PublishRefused);
                case Amqp0BasicAck or Amqp0BasicNack:
                    break;
                case var other:
                    throw Unexpected(other);
            }
        }
    }

    private async ValueTask GetAsync(string queue)
    {
        await channel.SendAsync(new Amqp0BasicGet(queue, NoAck: false).ToFrame(ChannelNumber)).ConfigureAwait(false);
        switch (await ReceiveMethodAsync<Amqp0Method>().ConfigureAwait(false))
        {
            case Amqp0BasicGetOk delivery:
                await WriteThenAcknowledgeAsync(delivery.DeliveryTag, await ReceiveContentAsync().ConfigureAwait(false)).ConfigureAwait(false);
                break;
            case Amqp0BasicGetEmpty:
                break;
            case var other:
                throw Unexpected(other);
        }
    }

    /// <summary>Writes the message body, then acknowledges the delivery with basic.ack; when the write fails the delivery is
    /// rejected with requeue, so the message stays on its queue (EXT-204).</summary>
    private async ValueTask WriteThenAcknowledgeAsync(ulong deliveryTag, byte[] body)
    {
        Amqp0ClientException? writeFailure = null;
        try
        {
            await WriteOutputAsync(body).ConfigureAwait(false);
        }
        catch (Amqp0ClientException failure)
        {
            writeFailure = failure;
        }

        if (writeFailure is not null)
        {
            await SendCloseBestEffortAsync(new Amqp0BasicReject(deliveryTag, Requeue: true).ToFrame(ChannelNumber)).ConfigureAwait(false);
            throw writeFailure;
        }

        await channel.SendAsync(new Amqp0BasicAck(deliveryTag, Multiple: false).ToFrame(ChannelNumber)).ConfigureAwait(false);
    }

    private async ValueTask<byte[]> ReceiveContentAsync()
    {
        var assembler = new Amqp0ContentAssembler(ChannelNumber);
        while (!assembler.Accept(await ReceiveFrameAsync().ConfigureAwait(false)))
        {
        }

        return assembler.Body;
    }

    private async ValueTask<T> CallAsync<T>(Amqp0Method request, ushort channelNumber)
        where T : Amqp0Method
    {
        await channel.SendAsync(request.ToFrame(channelNumber)).ConfigureAwait(false);
        return await ReceiveMethodAsync<T>().ConfigureAwait(false);
    }

    private async ValueTask<T> ReceiveMethodAsync<T>()
        where T : Amqp0Method
    {
        Amqp0Method? method;
        while ((method = await ReceiveAnsweringUnaskedAsync().ConfigureAwait(false)) is null)
        {
        }

        await ThrowIfClosedByServerAsync(method).ConfigureAwait(false);
        return method as T ?? throw Unexpected(method);
    }

    /// <summary>Waits, answering each channel.flow, until the broker lets content flow again (ADR-1200); any other method
    /// arriving meanwhile ends the transfer as the server's close or an unexpected method.</summary>
    private async ValueTask WaitUntilFlowIsActiveAsync()
    {
        while (!flowActive)
        {
            if (await ReceiveAnsweringUnaskedAsync().ConfigureAwait(false) is { } method)
            {
                await ThrowIfClosedByServerAsync(method).ConfigureAwait(false);
                throw Unexpected(method);
            }
        }
    }

    /// <summary>Reads one method; the methods the broker sends unasked are dealt with here and give <see langword="null"/>.
    /// A basic.return (the client never sets mandatory) is read with its content and skipped (ADR-1198); a channel.flow is
    /// answered with channel.flow-ok carrying the same active bit, which is remembered (section 1.5.2.3, ADR-1200).</summary>
    private async ValueTask<Amqp0Method?> ReceiveAnsweringUnaskedAsync()
    {
        switch (Amqp0MethodReader.Read(await ReceiveFrameAsync().ConfigureAwait(false)))
        {
            case Amqp0BasicReturn:
                await ReceiveContentAsync().ConfigureAwait(false);
                return null;
            case Amqp0ChannelFlow flow:
                flowActive = flow.Active;
                await channel.SendAsync(new Amqp0ChannelFlowOk(flow.Active).ToFrame(ChannelNumber)).ConfigureAwait(false);
                return null;
            case var method:
                return method;
        }
    }

    private async ValueTask<Amqp0Frame> ReceiveFrameAsync()
    {
        Amqp0Frame frame;
        do
        {
            frame = await channel.ReceiveAsync().ConfigureAwait(false);
        }
        while (frame.Type == Amqp0FrameType.Heartbeat);

        return frame;
    }

    private async ValueTask ThrowIfClosedByServerAsync(Amqp0Method method)
    {
        switch (method)
        {
            case Amqp0ConnectionClose close:
                await SendCloseBestEffortAsync(new Amqp0ConnectionCloseOk().ToFrame(0)).ConfigureAwait(false);
                throw ClosedByServer("connection.close", close.ReplyCode, close.ReplyText, awaitingLogin);
            case Amqp0ChannelClose close:
                await SendCloseBestEffortAsync(new Amqp0ChannelCloseOk().ToFrame(ChannelNumber)).ConfigureAwait(false);
                throw ClosedByServer("channel.close", close.ReplyCode, close.ReplyText, false);
        }
    }

    /// <summary>Sends <paramref name="closeFrame"/> best effort: the close-ok answering the server's close, or the connection.close
    /// signalling a connection exception for a malformed frame (sections 2.3.7 and 4.2.3).</summary>
    private async ValueTask SendCloseBestEffortAsync(Amqp0Frame closeFrame)
    {
        try
        {
            await channel.SendAsync(closeFrame).ConfigureAwait(false);
        }
        catch (Amqp0ClientException)
        {
            // The close or the malformed frame is the failure to report; a connection already gone cannot take the frame.
        }
    }

    private static Amqp0ClientException ClosedByServer(string methodName, ushort replyCode, string replyText, bool refusesLogin) =>
        new(refusesLogin || replyCode == AccessRefused ? CurlExitCode.LoginDenied : CurlExitCode.WeirdServerReply, Amqp0ClientMessages.ClosedByServer(methodName, replyCode, replyText));

    private static Amqp0ClientException Unexpected(Amqp0Method method) =>
        new(CurlExitCode.WeirdServerReply, Amqp0ClientMessages.UnexpectedMethod(method.ClassId, method.MethodId));

    private async ValueTask WriteOutputAsync(byte[] body)
    {
        try
        {
            await output.WriteAsync(body, cancellationToken).ConfigureAwait(false);
            // A loss the output would report only at the transfer's end must show now, before the acknowledgement (ADR-1688, EXT-217).
            await OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(output, cancellationToken).ConfigureAwait(false);
            // basic.ack takes the message off its queue, so --retry must not empty it from the output (ADR-1692).
            await UnrepeatableOutput.FlushDeclaringUnrepeatableAsync(output, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw new Amqp0ClientException(CurlExitCode.WriteError, Amqp0ClientMessages.OutputWriteFailed(body.Length));
        }

        BytesWritten += body.Length;
        progress.ReportDownloaded(BytesWritten, BytesWritten);
    }
}
