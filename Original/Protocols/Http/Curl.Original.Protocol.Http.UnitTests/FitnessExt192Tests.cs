using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>EXT-192: the log never writes a credential header's value (ADR-0222 decision 7, ADR-1595).</summary>
[TestClass]
public sealed class FitnessExt192Tests
{
    [TestMethod]
    public void RequestSent_TheHeadersOfTheFinding_HidesEveryCredentialAndShowsTheSafeHeaders()
    {
        RecordingDiagnosticLog log = new();
        byte[] head = Encoding.Latin1.GetBytes(
            "GET /k1 HTTP/1.1\r\nHost: 127.0.0.1:27011\r\nUser-Agent: curl/8.23.0\r\nAccept: */*\r\n"
            + "Authorization: Bearer A\r\nX-Api-Key: APIKEYSECRET3\r\nOcp-Apim-Subscription-Key: OCPSECRET\r\n"
            + "X-Auth-Token: XATSECRET\r\nCookie: c=C\r\n\r\n");

        new HttpExchangeLog(log, DiagnosticLogComponents.Http).RequestSent("GET", "/k1", head);

        CollectionAssert.AreEqual(
            new[]
            {
                "header sent Host: 127.0.0.1:27011",
                "header sent User-Agent: curl/8.23.0",
                "header sent Accept: */*",
                "header sent Authorization: (value not logged)",
                "header sent X-Api-Key: (value not logged)",
                "header sent Ocp-Apim-Subscription-Key: (value not logged)",
                "header sent X-Auth-Token: (value not logged)",
                "header sent Cookie: (value not logged)",
            },
            log.MessagesAt(DiagnosticLogLevel.Verbose));
    }

    [TestMethod]
    [DataRow("X-Request-Id", "7", "(value not logged)", DisplayName = "an unknown request header is hidden")]
    [DataRow("content-type", "text/plain", "text/plain", DisplayName = "a known-safe header, any case")]
    [DataRow("Range", "bytes=0-1", "bytes=0-1", DisplayName = "Range")]
    public void RequestSent_AHeader_LogsItsValueOnlyWhenKnownSafe(string name, string value, string expected)
    {
        RecordingDiagnosticLog log = new();
        byte[] head = Encoding.Latin1.GetBytes($"GET / HTTP/1.1\r\n{name}: {value}\r\n\r\n");

        new HttpExchangeLog(log, DiagnosticLogComponents.Http).RequestSent("GET", "/", head);

        Assert.AreEqual($"header sent {name}: {expected}", log.MessagesAt(DiagnosticLogLevel.Verbose).Single());
    }

    [TestMethod]
    [DataRow("X-Subject-Token", "TOKSECRET", "(value not logged)", DisplayName = "a token")]
    [DataRow("X-Api-Key", "KEYSECRET", "(value not logged)", DisplayName = "a key")]
    [DataRow("x-session-id", "SESSSECRET", "(value not logged)", DisplayName = "a session, any case")]
    [DataRow("X-Request-Id", "7", "7", DisplayName = "a custom header with no credential word")]
    [DataRow("WWW-Authenticate", "Basic realm=\"r\"", "Basic realm=\"r\"", DisplayName = "a challenge")]
    public void ReplyRead_AHeader_HidesItsValueWhenItsNameNamesACredential(string name, string value, string expected)
    {
        RecordingDiagnosticLog log = new();
        HttpResponseHead head = new(new HttpStatusLine(new Version(1, 1), 200, "OK"), [new(name, value)], ReadOnlyMemory<byte>.Empty, ReadOnlyMemory<byte>.Empty);

        new HttpExchangeLog(log, DiagnosticLogComponents.Http).ReplyRead(head);

        Assert.AreEqual($"header received {name}: {expected}", log.MessagesAt(DiagnosticLogLevel.Verbose).Single());
    }
}
