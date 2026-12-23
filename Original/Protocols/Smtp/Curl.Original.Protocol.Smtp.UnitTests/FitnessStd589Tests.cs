using System.Net;
using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Smtp;

/// <summary>STD-589 (BL-7058): the <c>-v</c> lines around SMTP failures, measured with curl 8.24.0.</summary>
[TestClass]
public sealed class FitnessStd589Tests
{
    private const string Opening = "220 mock\r\n250 mock\r\n";

    private const string UpToData = Opening + "250 OK\r\n250 OK\r\n354 go\r\n";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private async Task<List<string>> InfoLinesAsync(string replies, NetworkCredential? credentials = null)
    {
        var events = new RecordingTransferEvents();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18579/h"),
            Output = Stream.Null,
            Upload = new MemoryStream("x\r\n"u8.ToArray()),
            Mail = new MailRequestOptions { From = "a@b", Recipients = ["c@d"] },
            Credentials = credentials,
            Events = events,
        };

        await SmtpRun.ExecuteAsync(TestDiagnostics.For(TestContext), context, new ScriptedConnection(Encoding.Latin1.GetBytes(replies)));
        return events.Info;
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesAtMail_ShutsDownTheConnection()
    {
        List<string> info = await InfoLinesAsync(Opening);

        Assert.AreEqual("shutting down connection #0", info[^1]);
    }

    [TestMethod]
    [DataRow("", DisplayName = "server closes")]
    [DataRow("550 no\r\n", DisplayName = "message refused")]
    public async Task ExecuteAsync_FailureAtEndOfData_LeavesTheConnectionIntact(string reply)
    {
        List<string> info = await InfoLinesAsync(UpToData + reply);

        StringAssert.EndsWith(info[^1], " left intact");
    }

    [TestMethod]
    public async Task ExecuteAsync_ReplyLineTooLarge_WritesNoLineForIt()
    {
        List<string> info = await InfoLinesAsync(Opening + "250 " + new string('x', 70000) + "\r\n");

        Assert.DoesNotContain("A value or data field grew larger than allowed", info);
    }

    [TestMethod]
    public async Task ExecuteAsync_MoreBytesAfterTheStartTlsReply_ClosesTheConnection()
    {
        var events = new RecordingTransferEvents();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18579/h"),
            Output = Stream.Null,
            SslLevel = TransportSecurityLevel.Required,
            Events = events,
        };

        await SmtpRun.ExecuteAsync(TestDiagnostics.For(TestContext), context, new ScriptedConnection(Encoding.Latin1.GetBytes("220 mock\r\n250 STARTTLS\r\n220 go\r\nextra\r\n")));

        Assert.AreEqual("closing connection #0", events.Info[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ControlCharacterInTheUser_WritesCurlsLine()
    {
        List<string> info = await InfoLinesAsync(string.Empty, new NetworkCredential("u\r\n", "p"));

        CollectionAssert.AreEqual(new[] { "control code detected in credentials" }, info);
    }

    [TestMethod]
    public async Task ExecuteAsync_OnlyGssApiOfferedAndNotChosen_SaysNoneCouldBeSelected()
    {
        var events = new RecordingTransferEvents();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18579/h"),
            Output = Stream.Null,
            Credentials = new NetworkCredential("u", "p"),
            Events = events,
        };

        await SmtpRun.ExecuteAsync(TestDiagnostics.For(TestContext), context, new ScriptedConnection(Encoding.Latin1.GetBytes("220 mock\r\n250 AUTH GSSAPI\r\n")), new FakeSaslAuthenticator(null, null));

        Assert.Contains("SASL: no auth mechanism offered could be selected", events.Info);
    }
}

