using System.Net;
using System.Text;
using Curl.Extended.Protocol.Kafka.Wire;
using Curl.Extended.Protocol.Kafka.Wire.KafkaSasl;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Kafka.Client;

/// <summary>
/// EXT-225 (BL-6905): Kafka stores SCRAM credentials per mechanism (KIP-84), so a user who has only SCRAM-SHA-256 credentials on a
/// broker that enables both SCRAM mechanisms is refused by SCRAM-SHA-512 and logs in with SCRAM-SHA-256 on a new connection.
/// </summary>
[TestClass]
public sealed class KafkaScramSha256FallbackTests
{
    private const string Sha512 = "SCRAM-SHA-512";

    private const string Sha256 = "SCRAM-SHA-256";

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    private static string FixedNonce() => KafkaScramClientTests.ClientNonce;

    private static ScriptedKafkaConnection BrokerRefusingPlainOffering(params string[] mechanisms) => new(KafkaSaslTestBytes.HandshakeResponse(1, 33, mechanisms));

    private static ScriptedKafkaConnection BrokerRefusingTheScramPassword(string mechanism, params string[] enabled) => new(
        KafkaSaslTestBytes.HandshakeResponse(1, 0, enabled),
        KafkaSaslTestBytes.AuthenticateResponse(2, 0, null, Bytes(KafkaScramClientTests.ServerFirst)),
        KafkaSaslTestBytes.AuthenticateResponse(3, 58, "Authentication failed during authentication due to invalid credentials with SASL mechanism " + mechanism));

    private static ScriptedKafkaConnection BrokerAcceptingSha256() => new(
        KafkaSaslTestBytes.HandshakeResponse(1, 0, Sha512, Sha256),
        KafkaSaslTestBytes.AuthenticateResponse(2, 0, null, Bytes(KafkaScramClientTests.ServerFirst)),
        KafkaSaslTestBytes.AuthenticateResponse(3, 0, null, Bytes(KafkaScramClientTests.Sha256ServerFinal)),
        KafkaTestBytes.MetadataLeader(4, "broker", 9092),
        KafkaTestBytes.ProduceResponse(5, 0));

    private static Task<TransferResult> RunAsync(IConnector connector) =>
        new KafkaProtocolHandler(connector, FixedNonce).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("kafka://broker/orders"),
            Credentials = new NetworkCredential("user", "pencil"),
            Output = new MemoryStream(),
            PostData = Encoding.UTF8.GetBytes("x"),
        }).AsTask();

    [TestMethod]
    public async Task ExecuteAsync_Sha512RefusedAndSha256Enabled_LogsInWithSha256OnANewConnection()
    {
        ScriptedKafkaConnection sha512 = BrokerRefusingTheScramPassword(Sha512, Sha512, Sha256);
        ScriptedKafkaConnection sha256 = BrokerAcceptingSha256();

        TransferResult result = await RunAsync(new ScriptedKafkaConnector(
            ConnectResult.Connected(BrokerRefusingPlainOffering(Sha512, Sha256)), ConnectResult.Connected(sha512), ConnectResult.Connected(sha256)));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(KafkaSaslRequests.Handshake(1, Sha512), sha512.Writes[0]);
        CollectionAssert.AreEqual(KafkaSaslRequests.Handshake(1, Sha256), sha256.Writes[0]);
        CollectionAssert.AreEqual(KafkaRequests.Metadata(4, "orders"), sha256.Writes[3]);
    }

    [TestMethod]
    public async Task ExecuteAsync_Sha512RefusedAndSha256NotEnabled_EndsWithLoginDeniedNamingSha512()
    {
        TransferResult result = await RunAsync(new ScriptedKafkaConnector(
            ConnectResult.Connected(BrokerRefusingPlainOffering(Sha512)), ConnectResult.Connected(BrokerRefusingTheScramPassword(Sha512, Sha512))));

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, Sha512);
    }

    [TestMethod]
    public async Task ExecuteAsync_Sha256RefusedToo_EndsWithLoginDeniedNamingSha256()
    {
        TransferResult result = await RunAsync(new ScriptedKafkaConnector(
            ConnectResult.Connected(BrokerRefusingPlainOffering(Sha512, Sha256)),
            ConnectResult.Connected(BrokerRefusingTheScramPassword(Sha512, Sha512, Sha256)),
            ConnectResult.Connected(BrokerRefusingTheScramPassword(Sha256, Sha512, Sha256))));

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, Sha256);
    }
}
