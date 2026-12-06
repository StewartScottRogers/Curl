using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Mqtt;

/// <summary>
/// Pins fitness finding STD-317 (BL-6451): an MQTT topic that decodes to a control byte fails with
/// curl 8.23.0's <c>CURLE_URL_MALFORMAT</c> text, not the URL API's "Malformed input" text.
/// </summary>
[TestClass]
public sealed class FitnessStd317Tests
{
    [TestMethod]
    [DataRow("mqtt://127.0.0.1:24883/a%00b", DisplayName = "encoded NUL")]
    [DataRow("mqtt://127.0.0.1:24883/a%0Ab", DisplayName = "encoded line feed")]
    public void Decode_TopicWithAControlByte_FailsWithUrlMalformatText(string url)
    {
        MqttTransferException failure = Assert.ThrowsExactly<MqttTransferException>(
            () => MqttTopic.Decode(CurlUrl.Parse(url), MqttCommandLineText.Platform));

        Assert.AreEqual(CurlExitCode.UrlMalformat, failure.ExitCode);
        Assert.AreEqual("URL using bad/illegal format or missing URL", failure.Message);
    }
}
