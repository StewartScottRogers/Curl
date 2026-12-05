using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Conformance.UnitProgram.Hashes;
using Curl.Networking;

namespace Curl.Conformance.UnitProgram.Transport;

/// <summary>
/// The port of curl 8.23.0's <c>tests/unit/unit4782.c</c>: a TLS shutdown whose <c>close_notify</c> cannot be sent in one
/// go keeps the record it has made. The C program drives the Schannel filter's <c>shut_down</c> through six scenarios over a
/// lower filter whose send blocks, takes part of the record, or fails, and checks that the one record is made once, sent from
/// the unsent offset until the whole of it is delivered, and released exactly once by <c>close</c>. Curl's TLS is a
/// <see cref="System.Net.Security.SslStream" /> whose <c>close_notify</c> is one awaited write, so each scenario is a
/// <see cref="SslStreamConnection" /> (the build matched is Schannel) closed over a real TLS session whose client end writes
/// as <see cref="ScriptedWriteStream" /> says, and the checks are on what reaches the server end: 0 writes held back for two
/// turns, and 1 a first write cut to one byte, each deliver the alert as one whole TLS record, once, and the server reads the
/// end of the stream; 2 a write that never completes ends within the connection's bound with nothing delivered; 3 a failed
/// write is ignored with nothing delivered; 4 a transport that has ended gets none; 5 a TLS stream that cannot send gets
/// none. Every scenario closes the plaintext connection beneath exactly once and throws nothing. A failed check writes its
/// message and the scenario's number to standard error and counts one failure. The C program's token and
/// security-context bookkeeping has no counterpart, since SChannel is below <see cref="System.Net.Security.SslStream" />.
/// </summary>
public sealed class Unit4782TlsShutdownRetries : IUnitProgram
{
    private const int RecordHeaderLength = 5;

    private static readonly TimeSpan CloseNotifyBound = TimeSpan.FromMilliseconds(200);

    private static readonly TimeSpan GenerousWait = TimeSpan.FromSeconds(30);

    private static readonly Scenario[] Scenarios =
    [
        new("writes held back for two turns", stream => stream.TurnsToHoldWrites = 2, DeliversRecord: true),
        new("first write cut to one byte", stream => stream.SplitsFirstWrite = true, DeliversRecord: true),
        new("write never completes", stream => stream.NeverCompletesWrites = true, DeliversRecord: false),
        new("write fails", stream => stream.FailsWrites = true, DeliversRecord: false),
        new("transport already ended", static _ => { }, DeliversRecord: false, EndsTransport: true),
        new("TLS stream cannot send", static _ => { }, DeliversRecord: false, DisposesStream: true),
    ];

    /// <inheritdoc />
    public string ProgramName => "unit4782";

    /// <inheritdoc />
    public async Task<UnitProgramResult> RunAsync(UnitProgramContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        UnitChecks checks = new(context.StandardError, ProgramName);
        using X509Certificate2 certificate = CreateServerCertificate();
        for (int index = 0; index < Scenarios.Length; index++)
        {
            await RunScenarioAsync(checks, index, certificate, cancellationToken).ConfigureAwait(false);
        }

        return checks.Result;
    }

    private static async Task RunScenarioAsync(UnitChecks checks, int index, X509Certificate2 certificate, CancellationToken cancellationToken)
    {
        Scenario scenario = Scenarios[index];
        string name = $"scenario {index} ({scenario.Name})";
        await using TlsSession session = await TlsSession.OpenAsync(certificate, cancellationToken).ConfigureAwait(false);
        EndedConnection transport = new();
        ConnectionStream transportStream = new(transport);
        SslStreamConnection connection = new(session.ClientTls, transportStream, transport, null, string.Empty, matchesOpenSslBuild: false)
        {
            CloseNotifyTimeout = CloseNotifyTimeoutOf(scenario),
        };
        scenario.Arrange(session.Scripted);
        if (scenario.EndsTransport)
        {
            await transportStream.ReadAsync(new byte[1], cancellationToken).ConfigureAwait(false);
        }

        if (scenario.DisposesStream)
        {
            await session.ClientTls.DisposeAsync().ConfigureAwait(false);
        }

        session.Scripted.Recording = true;
        await connection.DisposeAsync().AsTask().WaitAsync(GenerousWait, cancellationToken).ConfigureAwait(false);

        checks.FailUnless(IsOneWholeRecord(session.Scripted.Recorded) == scenario.DeliversRecord, $"{name}: {(scenario.DeliversRecord ? "complete record delivered once" : "nothing is delivered")}");
        checks.FailUnless(scenario.DeliversRecord || session.Scripted.Recorded.Length == 0, $"{name}: no part of a record is delivered");
        checks.FailUnless(transport.DisposeCount == 1, $"{name}: close releases the connection exactly once");
        if (scenario.DeliversRecord)
        {
            int read = await session.ServerTls.ReadAsync(new byte[1], cancellationToken).AsTask().WaitAsync(GenerousWait, cancellationToken).ConfigureAwait(false);
            checks.FailUnless(read == 0, $"{name}: the server reads the end of the stream");
        }
    }

    // A scenario that delivers its record is given a generous bound, so a slow runner cannot cut it short (BL-6420); one that
    // must end with nothing delivered is given the short bound, so it ends quickly.
    private static TimeSpan CloseNotifyTimeoutOf(Scenario scenario) => scenario.DeliversRecord ? GenerousWait : CloseNotifyBound;

    /// <summary>Whether <paramref name="bytes" /> are exactly one TLS record: a 5-byte header whose length covers all the rest.</summary>
    private static bool IsOneWholeRecord(byte[] bytes)
    {
        byte[] padded = [.. bytes, .. new byte[RecordHeaderLength]];
        return bytes.Length == RecordHeaderLength + ((padded[3] << 8) | padded[4]);
    }

    private static X509Certificate2 CreateServerCertificate()
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pkcs12), null);
    }

    private sealed record Scenario(string Name, Action<ScriptedWriteStream> Arrange, bool DeliversRecord, bool EndsTransport = false, bool DisposesStream = false);

    /// <summary>A real TLS session over loopback: the client end writes through a <see cref="ScriptedWriteStream" />, and both ends are authenticated.</summary>
    private sealed class TlsSession : IAsyncDisposable
    {
        private readonly TcpListener listener;
        private readonly TcpClient client;
        private readonly TcpClient accepted;

        private TlsSession(TcpListener listener, TcpClient client, TcpClient accepted, ScriptedWriteStream scripted, SslStream clientTls, SslStream serverTls)
        {
            this.listener = listener;
            this.client = client;
            this.accepted = accepted;
            Scripted = scripted;
            ClientTls = clientTls;
            ServerTls = serverTls;
        }

        public ScriptedWriteStream Scripted { get; }

        public SslStream ClientTls { get; }

        public SslStream ServerTls { get; }

        public static async Task<TlsSession> OpenAsync(X509Certificate2 certificate, CancellationToken cancellationToken)
        {
            TcpListener listener = new(IPAddress.Loopback, 0);
            listener.Start();
            TcpClient client = new();
            Task<TcpClient> accepting = listener.AcceptTcpClientAsync(cancellationToken).AsTask();
            await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint, cancellationToken).ConfigureAwait(false);
            TcpClient accepted = await accepting.WaitAsync(GenerousWait, cancellationToken).ConfigureAwait(false);
            ScriptedWriteStream scripted = new(client.GetStream());
            SslStream clientTls = new(scripted, false, static (_, _, _, _) => true);
            SslStream serverTls = new(accepted.GetStream());
            Task serverHandshake = serverTls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, cancellationToken);
            await clientTls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "localhost" }, cancellationToken).ConfigureAwait(false);
            await serverHandshake.WaitAsync(GenerousWait, cancellationToken).ConfigureAwait(false);
            return new TlsSession(listener, client, accepted, scripted, clientTls, serverTls);
        }

        public async ValueTask DisposeAsync()
        {
            await ServerTls.DisposeAsync().ConfigureAwait(false);
            accepted.Dispose();
            client.Dispose();
            listener.Stop();
        }
    }
}
