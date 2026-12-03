using System.Net;
using Curl.Conformance.UnitProgram.Hashes;
using Curl.Original.Protocol.Mqtt;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance.UnitProgram.Transport;

/// <summary>
/// The port of curl 8.23.0's <c>tests/unit/unit1693.c</c>: MQTT packets sent over a connection that accepts them a
/// piece at a time, here <see cref="MqttProtocolHandler" /> over a connection that works through a script, one step per
/// send. The C program runs four scripts through a POST of <c>payload</c> to <c>/test</c> and checks, for each, that the
/// three packets (CONNECT of 26 bytes, PUBLISH of 15, DISCONNECT of 2) reach the wire whole and in order, that no
/// packet is sent before the one before it has drained, that the broker's CONNACK is read only after the CONNECT has
/// drained, that every script step is used, and the transfer's result: the <c>full</c> script, whole packets; the
/// <c>partial</c> script, pieces with would-block answers between them; the <c>zero</c> script, sends that accept no
/// byte; and the <c>send_error</c> script, a send that fails after 4 bytes of the PUBLISH, which is
/// <see cref="CurlExitCode.SendError" /> and no completed transfer. A would-block send is a send the connection retries
/// without a byte moving, the C program's <c>CURLE_AGAIN</c>; Curl writes a packet with one awaited write, so the
/// connection drains the packet through its script before the write returns. The C program's polling-direction check
/// has no counterpart, since Curl has no pollset. Every failed check writes its message to standard error, led by the
/// script's name, and counts one failure.
/// </summary>
/// <param name="clientIdentifierSuffix">The eight characters after <c>curl</c> in the client identifier, which curl leaves to chance.</param>
/// <param name="scripts">The scripts to run, in order.</param>
public sealed class Unit1693MqttPartialSends(string clientIdentifierSuffix, IReadOnlyList<Unit1693MqttPartialSends.SendScript> scripts) : IUnitProgram
{
    private const int ConnectLength = 26;

    private const int PublishLength = 15;

    private const int DisconnectLength = 2;

    private const int WireLength = ConnectLength + PublishLength + DisconnectLength;

    private static readonly byte[] Connack = [0x20, 0x02, 0x00, 0x00];

    private static readonly byte[] PublishAndDisconnect =
    [
        0x30, 0x0d, 0x00, 0x04, (byte)'t', (byte)'e', (byte)'s', (byte)'t', (byte)'p', (byte)'a', (byte)'y', (byte)'l', (byte)'o', (byte)'a', (byte)'d',
        0xe0, 0x00,
    ];

    /// <summary>Creates the port with the C program's four scripts and the client identifier <c>curlABCDEFGH</c>, whose CONNECT is the 26 bytes it expects.</summary>
    public Unit1693MqttPartialSends()
        : this("ABCDEFGH", CScripts)
    {
    }

    /// <summary>What a scripted send does.</summary>
    public enum SendAnswer
    {
        /// <summary>Takes the step's bytes, which may be none.</summary>
        Accepts,

        /// <summary>Takes nothing and would block, so the connection tries again.</summary>
        WouldBlock,

        /// <summary>Fails with a send error.</summary>
        Fails,
    }

    /// <summary>Gets the C program's four scripts: <c>full</c>, <c>partial</c>, <c>zero</c> and <c>send_error</c>.</summary>
    public static IReadOnlyList<SendScript> CScripts { get; } =
    [
        new("full", [new(ConnectLength, SendAnswer.Accepts), new(PublishLength, SendAnswer.Accepts), new(DisconnectLength, SendAnswer.Accepts)], CurlExitCode.Ok),
        new(
            "partial",
            [
                new(3, SendAnswer.Accepts), new(0, SendAnswer.WouldBlock), new(4, SendAnswer.Accepts), new(19, SendAnswer.Accepts),
                new(3, SendAnswer.Accepts), new(4, SendAnswer.Accepts), new(0, SendAnswer.WouldBlock), new(8, SendAnswer.Accepts),
                new(0, SendAnswer.WouldBlock), new(1, SendAnswer.Accepts), new(0, SendAnswer.WouldBlock), new(1, SendAnswer.Accepts),
            ],
            CurlExitCode.Ok),
        new(
            "zero",
            [
                new(0, SendAnswer.Accepts), new(ConnectLength, SendAnswer.Accepts), new(0, SendAnswer.Accepts), new(PublishLength, SendAnswer.Accepts),
                new(0, SendAnswer.Accepts), new(DisconnectLength, SendAnswer.Accepts),
            ],
            CurlExitCode.Ok),
        new("send_error", [new(ConnectLength, SendAnswer.Accepts), new(4, SendAnswer.Accepts), new(0, SendAnswer.Fails)], CurlExitCode.SendError),
    ];

    /// <inheritdoc />
    public string ProgramName => "unit1693";

    /// <inheritdoc />
    public async Task<UnitProgramResult> RunAsync(UnitProgramContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        UnitChecks checks = new(context.StandardError, ProgramName);
        foreach (SendScript script in scripts)
        {
            await RunScriptAsync(checks, script, cancellationToken).ConfigureAwait(false);
        }

        return checks.Result;
    }

    private async Task RunScriptAsync(UnitChecks checks, SendScript script, CancellationToken cancellationToken)
    {
        ScriptedBroker broker = new(script, checks);
        MqttProtocolHandler handler = new(new BrokerConnector(broker), () => clientIdentifierSuffix);
        TransferContext transfer = new()
        {
            Url = CurlUrl.Parse("mqtt://h/test"),
            Output = Stream.Null,
            PostData = "payload"u8.ToArray(),
            CancellationToken = cancellationToken,
        };

        TransferResult result = await handler.ExecuteAsync(transfer).ConfigureAwait(false);

        checks.FailUnless(result.ExitCode == script.ExpectedExitCode, $"{script.Name}: unexpected transfer result");
        checks.FailUnless(broker.StepsUsed == script.Steps.Count, $"{script.Name}: not all scripted sends were used");
        checks.FailUnless(broker.WireIsInOrder, $"{script.Name}: packets were not sent in order");
        checks.FailUnless(
            script.ExpectedExitCode == CurlExitCode.Ok ? broker.WrittenLength == WireLength : broker.WrittenLength < WireLength,
            $"{script.Name}: {(script.ExpectedExitCode == CurlExitCode.Ok ? "missing packet bytes" : "send failure marked the transfer complete")}");
    }

    /// <summary>One send of a script.</summary>
    /// <param name="Bytes">How many bytes of the packet the send takes, with <see cref="SendAnswer.Accepts" />.</param>
    /// <param name="Answer">What the send does.</param>
    public readonly record struct SendStep(int Bytes, SendAnswer Answer);

    /// <summary>A named script of sends and the exit code the transfer must end with.</summary>
    /// <param name="Name">The name the C program gives the script.</param>
    /// <param name="Steps">The sends, in order.</param>
    /// <param name="ExpectedExitCode">The exit code the transfer ends with.</param>
    public sealed record SendScript(string Name, IReadOnlyList<SendStep> Steps, CurlExitCode ExpectedExitCode);

    private sealed class BrokerConnector(ScriptedBroker broker) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(broker));
    }

    /// <summary>The broker end of the connection: drains each packet through the script and answers the CONNECT with a CONNACK.</summary>
    private sealed class ScriptedBroker(SendScript script, UnitChecks checks) : IConnection
    {
        private readonly List<byte> written = [];

        private byte[] connect = [];

        private int connackRead;

        /// <summary>Gets how many script steps the sends have used.</summary>
        public int StepsUsed { get; private set; }

        /// <summary>Gets how many bytes the script has accepted.</summary>
        public int WrittenLength => written.Count;

        /// <summary>Gets a value indicating whether what the script accepted is the CONNECT, then the PUBLISH, then the DISCONNECT, as far as it goes.</summary>
        public bool WireIsInOrder => written.SequenceEqual(((IEnumerable<byte>)[.. connect, .. PublishAndDisconnect]).Take(written.Count));

        public bool IsSecure { get; }

        public EndPoint? RemoteEndPoint { get; }

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            checks.FailUnless(written.Count == ConnectLength, "read while an outgoing packet is queued");
            checks.FailUnless(connackRead < Connack.Length, "unexpected read after CONNACK");
            int count = Math.Min(Connack.Length - connackRead, buffer.Length);
            Connack.AsMemory(connackRead, count).CopyTo(buffer);
            connackRead += count;
            return ValueTask.FromResult(count);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (written.Count == 0)
            {
                checks.FailUnless(buffer.Length == ConnectLength, "unexpected CONNECT size");
                checks.FailUnless(buffer.Span[..2].SequenceEqual<byte>([0x10, 0x18]), "unexpected CONNECT header");
                connect = buffer.ToArray();
            }

            checks.FailUnless(buffer.Length == PacketEnd(written.Count) - written.Count, "packet sent before previous packet drained");
            int pending = buffer.Length;
            do
            {
                pending -= Take(buffer.Span[^pending..]);
            }
            while (pending > 0);

            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private static int PacketEnd(int offset) =>
            offset < ConnectLength ? ConnectLength : offset < ConnectLength + PublishLength ? ConnectLength + PublishLength : WireLength;

        /// <summary>Runs the script's next send over the unsent bytes of a packet and returns how many it took.</summary>
        private int Take(ReadOnlySpan<byte> unsent)
        {
            bool scripted = StepsUsed < script.Steps.Count;
            checks.FailUnless(scripted, "unexpected send");
            SendStep step = scripted ? script.Steps[StepsUsed++] : new SendStep(0, SendAnswer.Fails);
            int offered = step.Answer == SendAnswer.WouldBlock ? 0 : step.Bytes;
            if (step.Answer == SendAnswer.Fails)
            {
                throw new IOException("The scripted send failed.");
            }

            checks.FailUnless(offered <= unsent.Length, "send script exceeds packet size");
            int taken = Math.Min(offered, unsent.Length);
            written.AddRange(unsent[..taken].ToArray());
            return taken;
        }
    }
}
