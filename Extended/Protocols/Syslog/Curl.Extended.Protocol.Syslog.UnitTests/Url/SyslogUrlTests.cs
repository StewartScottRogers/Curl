using Curl.Extended.Protocol.Syslog.Message;
using Curl.Extended.Protocol.Syslog.Url;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.UnitTests.Url;

[TestClass]
public sealed class SyslogUrlTests
{
    private static SyslogUrl Read(string url, string computerName = "box") =>
        SyslogUrl.Read(CurlUrl.Parse(url), () => computerName);

    private static SyslogException Refused(string url) =>
        Assert.ThrowsExactly<SyslogException>(() => Read(url));

    [TestMethod]
    public void Read_NoQuery_GivesEveryDefault()
    {
        SyslogUrl request = Read("syslog://collector/");

        Assert.AreEqual("collector", request.Host);
        Assert.AreEqual(514, request.Port);
        Assert.AreEqual(new SyslogMessageHeader(1, 5, "box", "curl", "-", "-", null, "-"), request.Header);
    }

    [TestMethod]
    public void Read_SyslogsWithNoPort_GivesPort6514()
    {
        Assert.AreEqual(6514, Read("syslogs://collector/").Port);
    }

    [TestMethod]
    public void Read_PortInUrl_GivesThatPort()
    {
        Assert.AreEqual(1514, Read("syslog://collector:1514/?").Port);
    }

    [TestMethod]
    public void Read_EveryKeyPercentEncoded_DecodesEach()
    {
        SyslogUrl request = Read(
            "syslog://c/?facility=local%30&&severity=%65rror&host=web%31&app=back%75p&procid=4%32&msgid=DIS%4B"
            + "&time=2026-12-25T10%3A00%3A00.5%2B01:30&sd=%5Ba%20b%3D%22c%22%5D&");

        Assert.AreEqual(
            new SyslogMessageHeader(16, 3, "web1", "backup", "42", "DISK", "2026-12-25T10:00:00.5+01:30", "[a b=\"c\"]"),
            request.Header);
    }

    [TestMethod]
    public void Read_HostGiven_DoesNotAskForTheComputersName()
    {
        SyslogUrl request = SyslogUrl.Read(CurlUrl.Parse("syslog://c/?host=-"), () => throw new InvalidOperationException());

        Assert.AreEqual("-", request.Header.HostName);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("two words")]
    [DataRow("café")]
    public void Read_ComputersNameRfc5424DoesNotAllow_SendsNil(string computerName)
    {
        Assert.AreEqual("-", Read("syslog://c/", computerName).Header.HostName);
    }

    [TestMethod]
    [DataRow("kern", 0)]
    [DataRow("user", 1)]
    [DataRow("mail", 2)]
    [DataRow("daemon", 3)]
    [DataRow("auth", 4)]
    [DataRow("syslog", 5)]
    [DataRow("lpr", 6)]
    [DataRow("news", 7)]
    [DataRow("uucp", 8)]
    [DataRow("cron", 9)]
    [DataRow("authpriv", 10)]
    [DataRow("ftp", 11)]
    [DataRow("local0", 16)]
    [DataRow("local1", 17)]
    [DataRow("local2", 18)]
    [DataRow("local3", 19)]
    [DataRow("local4", 20)]
    [DataRow("local5", 21)]
    [DataRow("local6", 22)]
    [DataRow("local7", 23)]
    [DataRow("0", 0)]
    [DataRow("12", 12)]
    [DataRow("23", 23)]
    public void Read_FacilityNameOrNumber_GivesItsNumber(string value, int facility)
    {
        Assert.AreEqual(facility, Read("syslog://c/?facility=" + value).Header.Facility);
    }

    [TestMethod]
    [DataRow("emerg", 0)]
    [DataRow("alert", 1)]
    [DataRow("crit", 2)]
    [DataRow("error", 3)]
    [DataRow("warning", 4)]
    [DataRow("notice", 5)]
    [DataRow("info", 6)]
    [DataRow("debug", 7)]
    [DataRow("7", 7)]
    public void Read_SeverityNameOrNumber_GivesItsNumber(string value, int severity)
    {
        Assert.AreEqual(severity, Read("syslog://c/?severity=" + value).Header.Severity);
    }

    [TestMethod]
    [DataRow("app", 48)]
    [DataRow("procid", 128)]
    [DataRow("msgid", 32)]
    [DataRow("host", 255)]
    public void Read_FieldAtAndOverItsLength_TakesTheFirstAndRefusesTheSecond(string key, int length)
    {
        Read($"syslog://c/?{key}={new string('a', length)}");

        Assert.AreEqual(CurlExitCode.UrlMalformat, Refused($"syslog://c/?{key}={new string('a', length + 1)}").ExitCode);
    }

    [TestMethod]
    [DataRow("-")]
    [DataRow("2024-02-29T23:59:59Z")]
    [DataRow("0000-02-29T00:00:00.123456-23:59")]
    public void Read_TimestampInRfc5424Form_KeepsItAsWritten(string time)
    {
        Assert.AreEqual(time, Read("syslog://c/?time=" + time).Header.Timestamp);
    }

    [TestMethod]
    [DataRow("-", "-")]
    [DataRow("%5Ba%5D", "[a]")]
    [DataRow(
        "%5Ba%5D%5Bb%4032473%20x%3D%22%22%20x%3D%22caf%C3%A9%20%5C%5C%20%5C%22%20%5C%5D%22%5D",
        "[a][b@32473 x=\"\" x=\"café \\\\ \\\" \\]\"]")]
    public void Read_StructuredDataRfc5424Allows_KeepsItDecoded(string encoded, string structuredData)
    {
        Assert.AreEqual(structuredData, Read("syslog://c/?sd=" + encoded).Header.StructuredData);
    }

    [TestMethod]
    [DataRow("severity=loud")]
    [DataRow("colour=red")]
    [DataRow("Severity=info")]
    [DataRow("app=a&app=a")]
    [DataRow("facility=24")]
    [DataRow("facility=-1")]
    [DataRow("facility=")]
    [DataRow("severity=8")]
    [DataRow("severity=Error")]
    [DataRow("app=")]
    [DataRow("app")]
    [DataRow("app=a%20b")]
    [DataRow("msgid=%7F")]
    [DataRow("host=caf%C3%A9")]
    [DataRow("app=%FF")]
    [DataRow("time=")]
    [DataRow("time=2026-00-01T10:00:00Z")]
    [DataRow("time=2026-12-00T10:00:00Z")]
    [DataRow("time=2026-12-25T10:60:00Z")]
    [DataRow("time=2026-12-25T10-00:00Z")]
    [DataRow("time=202x-12-25T10:00:00Z")]
    [DataRow("time=2026-12-25T10:00:00.Z")]
    [DataRow("time=2026-12-25T10:00:00.1")]
    [DataRow("time=2026-12-25T10:00:00+24:00")]
    [DataRow("time=2026-12-25T10:00:00+01-00")]
    [DataRow("time=2026-12-25T10:00:00+1:00")]
    [DataRow("time=2026-12-25T10:00:00*01:00")]
    [DataRow("sd=%5Ba%20b%3D%22c")]
    [DataRow("sd=%5Ba%20b%3D%22%5C")]
    [DataRow("sd=%5Ba")]
    [DataRow("time=now")]
    [DataRow("time=2026-12-25t10:00:00Z")]
    [DataRow("time=2026-12-25T10:00:00")]
    [DataRow("time=2026-02-29T10:00:00Z")]
    [DataRow("time=2026-13-01T10:00:00Z")]
    [DataRow("time=2026-12-25T24:00:00Z")]
    [DataRow("time=2026-12-25T10:00:60Z")]
    [DataRow("time=2026-12-25T10:00:00.1234567Z")]
    [DataRow("time=2026-12-25T10:00:00Z%0A")]
    [DataRow("sd=")]
    [DataRow("sd=a")]
    [DataRow("sd=%5B%5D")]
    [DataRow("sd=%5Ba%5Dx")]
    [DataRow("sd=x%5Ba%5D")]
    [DataRow("sd=%5Ba%5D%5Ba%5D")]
    [DataRow("sd=%5Ba%3Db%5D")]
    [DataRow("sd=%5Ba%20b%5D")]
    [DataRow("sd=%5Ba%20b%3Dc%5D")]
    [DataRow("sd=%5Ba%20b%3D%22%5D%22%5D")]
    [DataRow("sd=%5Ba%20b%3D%22%5Cx%22%5D")]
    [DataRow("sd=%5Ba%20b%3D%22%22%22%5D")]
    [DataRow("sd=%5Ba23456789012345678901234567890123%5D")]
    public void Read_ValueOrKeyTheSpecRefuses_EndsWithExit3(string query)
    {
        Assert.AreEqual(CurlExitCode.UrlMalformat, Refused("syslog://c/?" + query).ExitCode);
    }

    [TestMethod]
    public void Read_PathOtherThanSlash_EndsWithExit3()
    {
        Assert.AreEqual(CurlExitCode.UrlMalformat, Refused("syslog://c/log").ExitCode);
    }

    [TestMethod]
    public void Read_RefusedValueWithAControlCharacter_EscapesItInTheMessage()
    {
        Assert.IsFalse(Refused("syslog://c/?app=%1B").Message.Contains('\u001b', StringComparison.Ordinal));
    }
}
