using System.Text;
using Curl.Extended.Protocol.Syslog.Message;
using Curl.Extended.Protocol.Syslog.Url;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.UnitTests.Message;

/// <summary>The cases S1 to S6 of the syslog specification shared with Surl, version 1.</summary>
[TestClass]
public sealed class SyslogMessageBuilderTests
{
    private const string Fixed = "host=web1&time=2026-12-25T10:00:00Z";

    private static byte[] Build(string query, byte[] text, TimeProvider? timeProvider = null)
    {
        SyslogUrl url = SyslogUrl.Read(CurlUrl.Parse("syslog://c/?" + query), () => "web1");
        return new SyslogMessageBuilder(url.Header, timeProvider ?? TimeProvider.System).Build(text);
    }

    private static void AssertMessage(string expected, int length, string query, string text)
    {
        byte[] message = Build(query, Encoding.UTF8.GetBytes(text));

        CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(expected), message);
        Assert.HasCount(length, message);
    }

    [TestMethod]
    public void Build_CaseS1_GivesTheSpecsBytes() =>
        AssertMessage("<13>1 2026-12-25T10:00:00Z web1 curl - - - hello", 48, Fixed, "hello");

    [TestMethod]
    public void Build_CaseS2_GivesTheSpecsBytes() =>
        AssertMessage(
            "<131>1 2026-12-25T10:00:00Z web1 backup 42 DISK - disk full",
            59,
            Fixed + "&facility=local0&severity=error&app=backup&procid=42&msgid=DISK",
            "disk full");

    [TestMethod]
    public void Build_CaseS3_GivesTheSpecsBytes() =>
        AssertMessage(
            "<13>1 2026-12-25T10:00:00Z web1 curl - - [order@32473 id=\"7\" note=\"a\\]b\"] shipped",
            81,
            Fixed + "&sd=%5Border%4032473%20id%3D%227%22%20note%3D%22a%5C%5Db%22%5D",
            "shipped");

    [TestMethod]
    public void Build_CaseS4_SendsUtf8WithNoByteOrderMark() =>
        AssertMessage("<13>1 2026-12-25T10:00:00Z web1 curl - - - café", 48, Fixed, "café");

    [TestMethod]
    public async Task Build_CaseS5_GivesOneMessageForEachLineThatIsNotEmpty()
    {
        SyslogUploadLineReader lines = new(new MemoryStream("one\n\ntwo\n"u8.ToArray()));
        List<byte[]> messages = [];
        while (await lines.ReadLineAsync(CancellationToken.None) is { } line)
        {
            messages.Add(Build(Fixed, line));
        }

        Assert.HasCount(2, messages);
        CollectionAssert.AreEqual("<13>1 2026-12-25T10:00:00Z web1 curl - - - one"u8.ToArray(), messages[0]);
        CollectionAssert.AreEqual("<13>1 2026-12-25T10:00:00Z web1 curl - - - two"u8.ToArray(), messages[1]);
        Assert.HasCount(46, messages[0]);
        Assert.HasCount(46, messages[1]);
    }

    [TestMethod]
    public void Build_CaseS6_EndsAtStructuredData() =>
        AssertMessage("<13>1 2026-12-25T10:00:00Z web1 curl - - -", 42, Fixed, "");

    [TestMethod]
    public void Build_BytesThatAreNotUtf8_SendsThemAsGiven()
    {
        byte[] text = [0xEF, 0xBB, 0xBF, 0xFF, 0];

        CollectionAssert.AreEqual(text, Build(Fixed, text)[^text.Length..]);
    }

    [TestMethod]
    public void Build_NoTimeInUrl_GivesTheTimeOfTheProviderInUtc()
    {
        StoppedClock clock = new(new DateTimeOffset(2027, 1, 2, 5, 4, 5, 999, TimeSpan.FromHours(2)));

        string message = Encoding.UTF8.GetString(Build("host=web1", [], clock));

        Assert.AreEqual("<13>1 2027-01-02T03:04:05Z web1 curl - - -", message);
    }

    private sealed class StoppedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
