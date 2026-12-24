using System.Buffers.Binary;
using System.Net.Security;
using System.Security.Authentication;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// BL-7274, measured with curl 8.24.0 (OpenSSL 4.1.1) against <c>openssl s_server -tls1_2 -Verify 1</c> without <c>--cert</c>:
/// the server ends the handshake once it has seen that the client certificate is missing, exit 35, and
/// <c>%{ssl_verify_result}</c> is 1 with <c>-k</c> and with a <c>--cacert</c> that verifies the server alike.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    [DataRow(true, DisplayName = "-k")]
    [DataRow(false, DisplayName = "--cacert")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerRefusesAfterItsChainWasJudged_ReportsVerifyResultOne(bool insecure)
    {
        var options = Tls12Only(new TlsClientOptions(
            Insecure: insecure,
            CaCertificateFile: insecure ? null : WriteFile("server.pem", s_serverCertificate.ExportCertificatePem())));
        var events = new RecordingTransferEvents();

        var (result, secondFlight) = await HandshakeRefusedAfterTheClientsSecondFlightAsync(options, OpenSslBuild, events);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode, result.ErrorMessage);
        StringAssert.Contains(result.ErrorMessage, "alert handshake failure");
        CollectionAssert.AreEqual(new[] { (1L, false) }, events.VerifyResults);
        CollectionAssert.AreEqual(new byte[] { 22, 20, 22 }, RecordTypesIn(secondFlight), "one write carries ClientKeyExchange, ChangeCipherSpec and Finished");
    }

    private static byte[] RecordTypesIn(ReadOnlySpan<byte> records)
    {
        var types = new List<byte>();
        for (; !records.IsEmpty; records = records[(5 + BinaryPrimitives.ReadUInt16BigEndian(records[3..]))..])
        {
            types.Add(records[0]);
        }

        return [.. types];
    }

    // A TLS 1.2 server that sends its whole first flight, then answers the client's second with handshake_failure.
    private static async Task<(ConnectResult Result, byte[] SecondFlight)> HandshakeRefusedAfterTheClientsSecondFlightAsync(TlsClientOptions options, bool matchesSchannelBuild, ITransferEvents events)
    {
        var (client, clientSide) = InMemoryDuplexStream.CreatePair();
        var (serverSide, server) = InMemoryDuplexStream.CreatePair();
        await using var tlsServer = new SslStream(server);
        using var stop = new CancellationTokenSource();
        var serverHandshake = tlsServer.AuthenticateAsServerAsync(
            new SslServerAuthenticationOptions { ServerCertificate = s_serverCertificate, EnabledSslProtocols = SslProtocols.Tls12 }, stop.Token);
        var firstFlight = serverSide.CopyToAsync(clientSide, stop.Token);
        var refusal = RefuseTheSecondFlightAsync(clientSide, serverSide);

        var result = await Provider(options, matchesSchannelBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, false, Http11, CancellationToken.None);

        var secondFlight = await refusal;
        await stop.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => serverHandshake);
        await Assert.ThrowsAsync<OperationCanceledException>(() => firstFlight);
        return (result, secondFlight);
    }

    // Forwards the ClientHello, then takes what the client's next single write carried and refuses it.
    private static async Task<byte[]> RefuseTheSecondFlightAsync(Stream clientSide, Stream serverSide)
    {
        await serverSide.WriteAsync(await ReadOneWriteAsync(clientSide));
        var secondFlight = await ReadOneWriteAsync(clientSide);
        await clientSide.WriteAsync(HandshakeFailureAlert);
        return secondFlight;
    }

    private static async Task<byte[]> ReadOneWriteAsync(Stream stream)
    {
        var buffer = new byte[32 * 1024];
        return buffer[..await stream.ReadAsync(buffer)];
    }
}
