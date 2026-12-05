using System.Net;
using System.Text;
using Curl.Extended.Protocol.Kafka.Wire;
using Curl.Extended.Protocol.Kafka.Wire.KafkaSasl;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Kafka.Client;

/// <summary>Checks <c>--oauth2-bearer</c> against a scripted broker: SASL OAUTHBEARER of RFC 7628 and KIP-255 (BL-6245).</summary>
[TestClass]
public sealed class KafkaOAuthBearerTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000);

    private static Task<TransferResult> RunAsync(IConnector connector, string? token, NetworkCredential? credentials = null) =>
        new KafkaProtocolHandler(connector).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("kafka://broker/orders"),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { BearerToken = token },
            Credentials = credentials,
            Output = new MemoryStream(),
            PostData = Encoding.UTF8.GetBytes("hi"),
            TimeProvider = new FixedTimeProvider(Now),
        }).AsTask();

    [TestMethod]
    public void OAuthBearerMessage_Token_IsTheRfc7628ClientMessage()
    {
        CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("n,,\u0001auth=Bearer abc.def\u0001\u0001"), KafkaSaslRequests.OAuthBearerMessage("abc.def"));
    }

    [TestMethod]
    public async Task ExecuteAsync_BearerToken_AuthenticatesWithOAuthBearerThenProduces()
    {
        ScriptedKafkaConnection broker = new(
            KafkaSaslTestBytes.HandshakeResponse(1, 0, "OAUTHBEARER"),
            KafkaSaslTestBytes.AuthenticateResponse(2, 0),
            KafkaTestBytes.MetadataLeader(3, "broker", 9092),
            KafkaTestBytes.ProduceResponse(4, 0));

        TransferResult result = await RunAsync(new ScriptedKafkaConnector(ConnectResult.Connected(broker)), "tok.en");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(KafkaSaslRequests.Handshake(1, "OAUTHBEARER"), broker.Writes[0]);
        CollectionAssert.AreEqual(KafkaSaslRequests.AuthenticateOAuthBearer(2, "tok.en"), broker.Writes[1]);
        CollectionAssert.AreEqual(KafkaRequests.Metadata(3, "orders"), broker.Writes[2]);
    }

    [TestMethod]
    public async Task ExecuteAsync_BrokerWithoutOAuthBearer_EndsWithLoginDeniedNamingTheOption()
    {
        ScriptedKafkaConnection broker = new(KafkaSaslTestBytes.HandshakeResponse(1, 33, "PLAIN", "SCRAM-SHA-256"));

        TransferResult result = await RunAsync(new ScriptedKafkaConnector(ConnectResult.Connected(broker)), "tok");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("Kafka broker does not enable SASL OAUTHBEARER for --oauth2-bearer, it enables: PLAIN, SCRAM-SHA-256", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListenerWithoutSasl_EndsWithLoginDeniedNamingTheOption()
    {
        ScriptedKafkaConnection broker = new(KafkaSaslTestBytes.HandshakeResponse(1, 33));

        TransferResult result = await RunAsync(new ScriptedKafkaConnector(ConnectResult.Connected(broker)), "tok");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("SASL is not enabled on the Kafka listener, it offers no SASL mechanism for --oauth2-bearer", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_TokenRefused_EndsWithLoginDeniedWithoutTheToken()
    {
        ScriptedKafkaConnection broker = new(
            KafkaSaslTestBytes.HandshakeResponse(1, 0, "OAUTHBEARER"),
            KafkaSaslTestBytes.AuthenticateResponse(2, 58, "Authentication failed: invalid token"));

        TransferResult result = await RunAsync(new ScriptedKafkaConnector(ConnectResult.Connected(broker)), "secret-token");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("Kafka SASL OAUTHBEARER authentication failed: Authentication failed: invalid token", result.ErrorMessage);
        Assert.DoesNotContain("secret-token", result.ErrorMessage!);
    }

    [TestMethod]
    public async Task ExecuteAsync_EmptyBearerToken_SendsNoSaslRequest()
    {
        ScriptedKafkaConnection broker = new(KafkaTestBytes.MetadataLeader(1, "broker", 9092), KafkaTestBytes.ProduceResponse(2, 0));

        TransferResult result = await RunAsync(new ScriptedKafkaConnector(ConnectResult.Connected(broker)), string.Empty);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(KafkaRequests.Metadata(1, "orders"), broker.Writes[0]);
    }

    [TestMethod]
    public async Task ExecuteAsync_UserAndBearerToken_UsesThePlainLogin()
    {
        ScriptedKafkaConnection broker = new(
            KafkaSaslTestBytes.HandshakeResponse(1, 0, "PLAIN"),
            KafkaSaslTestBytes.AuthenticateResponse(2, 0),
            KafkaTestBytes.MetadataLeader(3, "broker", 9092),
            KafkaTestBytes.ProduceResponse(4, 0));

        TransferResult result = await RunAsync(new ScriptedKafkaConnector(ConnectResult.Connected(broker)), "tok", new NetworkCredential("u", "p"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(KafkaSaslRequests.Handshake(1), broker.Writes[0]);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
