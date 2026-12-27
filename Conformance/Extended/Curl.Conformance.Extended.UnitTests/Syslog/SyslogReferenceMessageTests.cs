using System.Text;
using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.Syslog;

namespace Curl.Conformance.Extended.UnitTests.Syslog;

/// <summary>The reference receiver's reading of RFC 5424, apart from curl: what it takes and what it refuses.</summary>
[TestClass]
public sealed class SyslogReferenceMessageTests
{
    private const string Head = "<34>1 2026-10-11T22:14:15.003Z mymachine su - ID47 ";

    [TestMethod]
    public void Parse_AllFields_GivesEach()
    {
        SyslogReferenceMessage message = SyslogReferenceMessage.Parse(Encoding.UTF8.GetBytes("<165>1 2026-10-11T22:14:15+01:00 host app 8710 ID47 [a@1 k=\"v \\\" \\\\ \\] é\"][b] text\nmore"));

        Assert.AreEqual(165, message.Priority);
        Assert.AreEqual("2026-10-11T22:14:15+01:00", message.Timestamp);
        Assert.AreEqual("host", message.HostName);
        Assert.AreEqual("app", message.AppName);
        Assert.AreEqual("8710", message.ProcessId);
        Assert.AreEqual("ID47", message.MessageId);
        Assert.AreEqual("[a@1 k=\"v \\\" \\\\ \\] \u00C3\u00A9\"][b]", message.StructuredData);
        CollectionAssert.AreEqual("text\nmore"u8.ToArray(), message.Text);
    }

    [TestMethod]
    [DataRow("<0>1 - - - - - -", -1)]
    [DataRow("<191>1 - - - - - - ", 0)]
    [DataRow("<13>1 - - - - - - \u00EF\u00BB\u00BFok", 5)]
    [DataRow("<13>1 - - - - - - \u00FF", 1)]
    public void Parse_NilFieldsAndAnyMessage_Accepts(string latin1, int textLength)
    {
        SyslogReferenceMessage message = SyslogReferenceMessage.Parse(Encoding.Latin1.GetBytes(latin1));

        Assert.AreEqual(textLength, message.Text?.Length ?? -1);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("hello")]
    [DataRow("<192>1 - - - - - -")]
    [DataRow("<013>1 - - - - - -")]
    [DataRow("<13>2 - - - - - -")]
    [DataRow("<13>1 - - - - -")]
    [DataRow("<13>1  - - - - - -")]
    [DataRow("<13>1 2026-10-11 22:14:15Z - - - - -")]
    [DataRow("<13>1 2026-02-30T22:14:15Z - - - - -")]
    [DataRow("<13>1 2026-10-11T24:00:00Z - - - - -")]
    [DataRow("<13>1 2026-10-11T22:14:15.1234567Z - - - - -")]
    [DataRow("<13>1 2026-10-11T22:14:15 - - - - -")]
    [DataRow("<13>1 - h\u00C3\u00A9 - - - -")]
    [DataRow("<13>1 - - a123456789b123456789c123456789d123456789e12345678 - - -")]
    [DataRow("<13>1 - - - - - x")]
    [DataRow("<13>1 - - - - - [a k=v]")]
    [DataRow("<13>1 - - - - - [a k=\"]\"]")]
    [DataRow("<13>1 - - - - - [a][a]")]
    [DataRow("<13>1 - - - - - [a k=\"\u00FF\"]")]
    [DataRow("<13>1 - - - - - -x")]
    [DataRow("<13>1 - - - - - - \u00EF\u00BB\u00BF\u00FF")]
    public void Parse_Malformed_Refuses(string latin1) =>
        Assert.ThrowsExactly<FormatException>(() => SyslogReferenceMessage.Parse(Encoding.Latin1.GetBytes(latin1)));

    [TestMethod]
    public void Parse_OverLongHeaderField_IsRefusedForEveryField()
    {
        Assert.ThrowsExactly<FormatException>(() => SyslogReferenceMessage.Parse(Encoding.ASCII.GetBytes(Head.Replace("ID47", new string('x', 33), StringComparison.Ordinal) + "-")));
    }

    [TestMethod]
    public void Split_Frames_GivesEachMessage()
    {
        IReadOnlyList<byte[]> messages = SyslogReferenceOctetCounting.Split("3 a b10 0123456789"u8);

        CollectionAssert.AreEqual(new[] { "a b", "0123456789" }, messages.Select(Encoding.ASCII.GetString).ToArray());
    }

    [TestMethod]
    [DataRow("x")]
    [DataRow(" x")]
    [DataRow("03 abc")]
    [DataRow("-1 a")]
    [DataRow("1x a")]
    [DataRow("4 abc")]
    [DataRow("1 a ")]
    [DataRow("99999999999 a")]
    public void Split_MalformedFraming_Refuses(string stream) =>
        Assert.ThrowsExactly<FormatException>(() => SyslogReferenceOctetCounting.Split(Encoding.ASCII.GetBytes(stream)));

    [TestMethod]
    public void Answer_Datagrams_RecordsTheGoodAndRefusesTheMalformedWithoutAnswering()
    {
        SyslogReferenceReceiver receiver = new();

        Assert.IsEmpty(receiver.Answer("<13>1 - - - - - -"u8.ToArray()));
        Assert.IsEmpty(receiver.Answer("hello"u8.ToArray()));

        Assert.HasCount(1, receiver.Messages);
        Assert.HasCount(1, receiver.Refusals);
    }

    [TestMethod]
    public async Task ServeAsync_StreamWithBadFraming_RefusesItWhole()
    {
        SyslogReferenceReceiver receiver = new();
        ReferenceConnection connection = new(new MemoryStream("17 <13>1 - - - - - -nonsense"u8.ToArray()), new WireExchange(514, ReferenceTransport.Tcp));

        await receiver.ServeAsync(connection, CancellationToken.None);

        Assert.IsEmpty(receiver.Messages);
        Assert.HasCount(1, receiver.Refusals);
        Assert.IsNull(receiver.ConnectionFailure);
    }
}
