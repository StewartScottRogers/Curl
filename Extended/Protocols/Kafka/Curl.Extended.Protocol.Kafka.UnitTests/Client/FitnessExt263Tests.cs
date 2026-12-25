using System.Text;
using Curl.Extended.Protocol.Kafka.Wire;
using Curl.Extended.Protocol.Kafka.Wire.KafkaSasl;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Kafka.Client;

/// <summary>EXT-263: a refused OAUTHBEARER token is exit 67, and a broker port out of range is exit 8.</summary>
[TestClass]
public sealed class FitnessExt263Tests
{
    [TestMethod]
    public async Task ExecuteAsync_TokenAnsweredWithAChallenge_EndsWithLoginDenied()
    {
        ScriptedKafkaConnection broker = new(
            KafkaSaslTestBytes.HandshakeResponse(1, 0, "OAUTHBEARER"),
            KafkaSaslTestBytes.AuthenticateResponse(2, 0, authBytes: Encoding.UTF8.GetBytes("{\"status\":\"invalid_token\"}")));

        TransferResult result = await RunAsync(broker, "garbage");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("Kafka SASL OAUTHBEARER authentication failed: {\"status\":\"invalid_token\"}", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(-1493145194)]
    [DataRow(65536)]
    public async Task ExecuteAsync_BrokerPortOutOfRange_EndsWithWeirdServerReply(int port)
    {
        ScriptedKafkaConnection broker = new(KafkaTestBytes.MetadataLeader(1, "broker", port));

        TransferResult result = await RunAsync(broker, null);

        Assert.AreEqual((CurlExitCode.WeirdServerReply, $"Kafka broker port {port} is out of range"), (result.ExitCode, result.ErrorMessage));
    }

    private static async Task<TransferResult> RunAsync(ScriptedKafkaConnection broker, string? token) =>
        await new KafkaProtocolHandler(new ScriptedKafkaConnector(ConnectResult.Connected(broker))).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("kafka://broker/orders"),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { BearerToken = token },
            Output = new MemoryStream(),
        });
}
