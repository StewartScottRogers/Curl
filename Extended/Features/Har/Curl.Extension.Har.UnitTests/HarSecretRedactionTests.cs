using System.Text;
using System.Text.Json;

namespace Curl.Extension.Har.UnitTests;

/// <summary>What the archive holds where a request or response carried a secret (ADR-1747).</summary>
[TestClass]
public sealed class HarSecretRedactionTests
{
    private static JsonElement EntryOf(KeyValuePair<string, string>[] requestHeaders, KeyValuePair<string, string>[] responseHeaders, BytesBody? postData)
    {
        HarExchange exchange = new(
            DateTimeOffset.UnixEpoch,
            "POST",
            "http://example.com/",
            requestHeaders,
            postData,
            TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 200, ResponseHeaders = responseHeaders } },
            [],
            1000);
        using var document = JsonDocument.Parse(HarDocument.Write([exchange]));
        return document.RootElement.GetProperty("log").GetProperty("entries")[0].Clone();
    }

    private static string ValueOf(JsonElement entry, string message, string name) =>
        entry.GetProperty(message).GetProperty("headers").EnumerateArray().First(header => header.GetProperty("name").GetString() == name).GetProperty("value").GetString()!;

    private static BytesBody Body(string text, string contentType = "application/x-www-form-urlencoded") => new(Encoding.UTF8.GetBytes(text), contentType);

    [TestMethod]
    [DataRow("Authorization", "Basic dTpTRUNSRVQ=")]
    [DataRow("proxy-authorization", "Basic dTpTRUNSRVQ=")]
    [DataRow("Cookie", "id=SECRET")]
    [DataRow("X-Api-Key", "SECRET")]
    public void Write_CredentialRequestHeader_IsWrittenRedacted(string name, string value)
    {
        var entry = EntryOf([new(name, value), new("Accept", "text/plain")], [], null);

        Assert.AreEqual("REDACTED", ValueOf(entry, "request", name));
        Assert.AreEqual("text/plain", ValueOf(entry, "request", "Accept"));
    }

    [TestMethod]
    [DataRow("Set-Cookie")]
    [DataRow("set-cookie2")]
    public void Write_ResponseCookie_IsWrittenRedacted(string name)
    {
        var entry = EntryOf([], [new(name, "id=SECRET; Path=/"), new("Content-Type", "text/plain")], null);

        Assert.AreEqual("REDACTED", ValueOf(entry, "response", name));
        Assert.AreEqual("text/plain", ValueOf(entry, "response", "Content-Type"));
    }

    [TestMethod]
    public void Write_FormBodyWithAPasswordField_RedactsItsValueAndKeepsTheOriginalBodySize()
    {
        const string Form = "user=bob&password=hu#nter2&pass%77ord=SECRET&flag&next=%2Fcb%3Ftoken%3DSECRET";

        var request = EntryOf([], [], Body(Form)).GetProperty("request");

        Assert.AreEqual("user=bob&password=REDACTED&pass%77ord=REDACTED&flag&next=REDACTED", request.GetProperty("postData").GetProperty("text").GetString());
        Assert.AreEqual(Form.Length, request.GetProperty("bodySize").GetInt32());
    }

    [TestMethod]
    public void Write_BodyWhoseGivenContentTypeIsAForm_IsRedacted()
    {
        var entry = EntryOf([new("content-type", "Application/X-WWW-Form-Urlencoded; charset=utf-8")], [], Body("password=SECRET", "text/plain"));

        Assert.AreEqual("password=REDACTED", entry.GetProperty("request").GetProperty("postData").GetProperty("text").GetString());
    }

    [TestMethod]
    public void Write_BodyThatIsNotAForm_IsWrittenAsItIs()
    {
        const string Json = """{"password":"kept","q":"a&token=kept"}""";

        var entry = EntryOf([new("Content-Type", "application/json")], [], Body(Json));

        Assert.AreEqual(Json, entry.GetProperty("request").GetProperty("postData").GetProperty("text").GetString());
    }
}
