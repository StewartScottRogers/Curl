using System.Text;

using Curl.Extension.Abstractions.Arguments;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.HttpFile;

/// <summary>BL-7483: the URL of a .http file is requested as written, REST Client's forms are read, and no value adds a header or a request.</summary>
[TestClass]
public sealed class FitnessExt319And340Tests
{
    [TestMethod]
    [DataRow("DELETE http://h/files/report [old]", "http://h/files/report%20[old]")]
    [DataRow("DELETE http://h/search?name=John Smith&all=false", "http://h/search?name=John%20Smith&all=false")]
    [DataRow("DELETE http://h/items/{b,c}", "http://h/items/{b,c}")]
    [DataRow("DELETE http://h/a?x=1[1] HTTP/1.1", "http://h/a?x=1[1]")]
    [DataRow("DELETE\thttp://h/a b  http/2", "http://h/a%20b")]
    [DataRow("DELETE http://h/a HTTP/x", "http://h/a%20HTTP/x")]
    [DataRow("DELETE http://h/a HTTP/12", "http://h/a%20HTTP/12")]
    [DataRow("DELETE http://h/a HTTP/1.x", "http://h/a%20HTTP/1.x")]
    [DataRow("DELETE http://h/a HTTP/x.1", "http://h/a%20HTTP/x.1")]
    [DataRow("DELETE http://h/a HTTP/1-1", "http://h/a%20HTTP/1-1")]
    public void ArgumentsFor_Url_IsOneUrlRequestedAsWritten(string line, string url)
    {
        CollectionAssert.AreEqual(new[] { "-X", "DELETE", "--globoff", url }, Arguments(line));
    }

    [TestMethod]
    public void ArgumentsFor_QueryLines_KeepTheirSpaces()
    {
        CollectionAssert.AreEqual(new[] { "--globoff", "http://h/s?a=1%202&b=%203" }, Arguments("GET http://h/s\n?a=1 2\n&b= 3"));
    }

    [TestMethod]
    [DataRow("127.0.0.1:8080", "http://127.0.0.1:8080/x")]
    [DataRow("h:443", "https://h:443/x")]
    [DataRow("h:8443", "https://h:8443/x")]
    public void ArgumentsFor_PathWithAHostHeader_IsRequestedFromThatServer(string host, string url)
    {
        CollectionAssert.AreEqual(new[] { "--globoff", url, "-H", "Host: " + host }, Arguments($"GET /x HTTP/1.1\nHost: {host}"));
    }

    [TestMethod]
    [DataRow("Basic user pass", "Basic dXNlcjpwYXNz")]
    [DataRow("basic user:pass", "Basic dXNlcjpwYXNz")]
    [DataRow("Basic user  pass word", "Basic dXNlcjpwYXNzIHdvcmQ=")]
    [DataRow("Basic dXNlcjpwYXNz", "Basic dXNlcjpwYXNz")]
    [DataRow("Basic two words:", "Basic dHdvOndvcmRzOg==")]
    [DataRow("Bearer a b", "Bearer a b")]
    public void ArgumentsFor_BasicCredentials_AreEncodedAsRestClientDoes(string written, string sent)
    {
        CollectionAssert.AreEqual(new[] { "--globoff", "http://h/", "-H", "Authorization: " + sent }, Arguments("GET http://h/\nAuthorization: " + written));
    }

    [TestMethod]
    public void ArgumentsFor_AmpersandLinesOfAFormBody_ContinueTheLineBefore()
    {
        string[] arguments = Arguments("POST http://h/\nContent-Type: application/x-www-form-urlencoded\n\na=1\n&b=2\n  &c=3");

        Assert.AreEqual("a=1&b=2&c=3", arguments[^1]);
    }

    [TestMethod]
    public void ArgumentsFor_AmpersandLinesOfAnotherBody_AreLeftAsLines()
    {
        Assert.AreEqual("a=1\n&b=2", Arguments("POST http://h/\n\na=1\n&b=2")[^1]);
    }

    [TestMethod]
    [DataRow("GET http://h/a\u0001b", "the URL holds a control character")]
    [DataRow("GET http://h/a\tb", "the URL holds a control character")]
    [DataRow("GET -K/etc/x", "the URL starts with '-'")]
    [DataRow("FROB http://h/", "not a request line")]
    [DataRow("GET /x", "needs a Host header")]
    [DataRow("GET /x\nHost: ", "needs a Host header")]
    [DataRow("GET /x\nHost: h/other", "needs a Host header")]
    [DataRow("GET http://h/\nX A: 1", "the header name is not a token")]
    [DataRow("GET http://h/\n@secrets: 1", "the header name is not a token")]
    [DataRow("GET http://h/\nX-A: 1\u00002", "the header value holds a CR, LF or NUL")]
    [DataRow("GET http://h/\nX-A: 1\r2", "the header value holds a CR, LF or NUL")]
    public void ArgumentsFor_WhatCannotBeSent_IsRefusedWithTheFileAndLine(string text, string reason)
    {
        ArgumentExpansionException refused = Assert.ThrowsExactly<ArgumentExpansionException>(() => Arguments("\n" + text));

        Assert.AreEqual(CurlExitCode.FailedInit, refused.ExitCode);
        StringAssert.Contains(refused.Message, reason);
        StringAssert.Contains(refused.Message, "a.http line ");
    }

    [TestMethod]
    [DataRow("a\nHost: evil")]
    [DataRow("a\r\n\r\nDELETE / HTTP/1.1")]
    public void ArgumentsFor_ValueHoldingALineBreak_AddsNoHeaderAndNoRequest(string value)
    {
        Assert.ThrowsExactly<ArgumentExpansionException>(() => Arguments("GET http://h/{{v}}", value));
        Assert.ThrowsExactly<ArgumentExpansionException>(() => Arguments("GET http://h/\nX-A: {{v}}", value));
    }

    [TestMethod]
    public void ArgumentsFor_ValueHoldingSpacesAndBraces_StaysInItsPlace()
    {
        CollectionAssert.AreEqual(
            new[] { "--globoff", "http://h/{1,2}%20HTTP/1.1%20x?q={1,2}%20HTTP/1.1%20x", "-H", "X-A: {1,2} HTTP/1.1 x" },
            Arguments("GET http://h/{{v}}?q={{v}}\nX-A: {{v}}", "{1,2} HTTP/1.1 x"));
    }

    private static string[] Arguments(string text, string value = "")
    {
        Dictionary<string, byte[]> files = new() { ["a.http"] = Encoding.UTF8.GetBytes(text) };
        ArgumentExpansionContext context = new(name => name == "V" ? value : null, path => files.GetValueOrDefault(path));
        if (text.Contains("{{v}}", StringComparison.Ordinal))
        {
            files["a.http"] = Encoding.UTF8.GetBytes("@v = {{$processEnv V}}\n" + text);
        }

        return [.. new HttpFileArgumentExpander().ArgumentsFor(new ClaimedArguments("a.http", [], []), context)];
    }
}
