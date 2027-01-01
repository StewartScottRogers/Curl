using System.Text;
using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.Syslog;
using Curl.Console;

namespace Curl.Conformance.Extended.UnitTests.Syslog;

/// <summary>
/// Every case of the syslog specification shared with Surl (S1 to S6 and C1 to C4, <c>Syslog.md</c>) through the whole
/// of curl against the reference receiver. The expected bytes are the specification's tables'.
/// </summary>
[TestClass]
public sealed class SyslogReferenceReceiverCaseTests
{
    private const string Fixed = "host=web1&time=2026-12-25T10:00:00Z";
    private const string Head = "<13>1 2026-12-25T10:00:00Z web1 curl - - -";

    private static readonly Dictionary<string, (string Query, string[] Options, string[] Messages, int[] Lengths)> Cases = new()
    {
        ["S1"] = (Fixed, ["-d", "hello"], [Head + " hello"], [48]),
        ["S2"] = (Fixed + "&facility=local0&severity=error&app=backup&procid=42&msgid=DISK", ["-d", "disk full"], ["<131>1 2026-12-25T10:00:00Z web1 backup 42 DISK - disk full"], [59]),
        ["S3"] = (Fixed + "&sd=%5Border%4032473%20id%3D%227%22%20note%3D%22a%5C%5Db%22%5D", ["-d", "shipped"], ["<13>1 2026-12-25T10:00:00Z web1 curl - - [order@32473 id=\"7\" note=\"a\\]b\"] shipped"], [81]),
        ["S4"] = (Fixed, ["-d", "caf\u00E9"], [Head + " caf\u00E9"], [48]),
        ["S5"] = (Fixed, [], [Head + " one", Head + " two"], [46, 46]),
        ["S6"] = (Fixed, ["-d", ""], [Head], [42]),
    };

    [TestMethod]
    [SpecRequirement("Syslog:case-S1")]
    [SpecRequirement("Syslog:case-S2")]
    [SpecRequirement("Syslog:case-S3")]
    [SpecRequirement("Syslog:case-S4")]
    [SpecRequirement("Syslog:case-S5")]
    [SpecRequirement("Syslog:case-S6")]
    [DataRow("S1", "udp")]
    [DataRow("S2", "udp")]
    [DataRow("S3", "udp")]
    [DataRow("S4", "udp")]
    [DataRow("S5", "udp")]
    [DataRow("S6", "udp")]
    [DataRow("S1", "tcp")]
    [DataRow("S2", "tcp")]
    [DataRow("S3", "tcp")]
    [DataRow("S4", "tcp")]
    [DataRow("S5", "tcp")]
    [DataRow("S6", "tcp")]
    [DataRow("S1", "tls")]
    [DataRow("S2", "tls")]
    [DataRow("S3", "tls")]
    [DataRow("S4", "tls")]
    [DataRow("S5", "tls")]
    [DataRow("S6", "tls")]
    public async Task SendCase_ReceiverTakesTheSpecificationsBytes(string name, string transport)
    {
        (string query, string[] options, string[] expected, int[] lengths) = Cases[name];
        string directory = Directory.CreateTempSubdirectory("syslog-case-").FullName;
        try
        {
            string file = Path.Combine(directory, "lines.txt");
            await File.WriteAllBytesAsync(file, "one\n\ntwo\n"u8.ToArray());
            string[] text = options.Length > 0 ? options : ["-T", file];
            SyslogReferenceReceiver receiver = ReceiverFor(transport);

            CurlRunResult result = await RunAsync(receiver, transport, [.. text, .. OptionsFor(transport), UrlFor(transport, query)]);

            Assert.AreEqual(0, result.ExitCode, Encoding.UTF8.GetString(result.StandardError));
            Assert.IsEmpty(result.StandardOutput);
            Assert.IsEmpty(receiver.Refusals, string.Join('\n', receiver.Refusals));
            Assert.IsNull(receiver.ConnectionFailure);
            CollectionAssert.AreEqual(expected, receiver.Messages.Select(Encoding.UTF8.GetString).ToArray());
            CollectionAssert.AreEqual(lengths, receiver.Messages.Select(message => message.Length).ToArray());
            string framed = transport == "udp" ? string.Empty : string.Concat(expected.Select((message, index) => $"{lengths[index]} {message}"));
            CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(framed), receiver.StreamReceived);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [SpecRequirement("Syslog:case-C1")]
    [SpecRequirement("Syslog:case-C2")]
    [DataRow("severity=loud", "udp")]
    [DataRow("severity=loud", "tcp")]
    [DataRow("severity=loud", "tls")]
    [DataRow("colour=red", "udp")]
    [DataRow("colour=red", "tcp")]
    [DataRow("colour=red", "tls")]
    public async Task RefusedUrl_EndsWithExit3AndSendsNothing(string refused, string transport)
    {
        SyslogReferenceReceiver receiver = ReceiverFor(transport);

        CurlRunResult result = await RunAsync(receiver, transport, ["-d", "hello", .. OptionsFor(transport), UrlFor(transport, $"{Fixed}&{refused}")]);

        Assert.AreEqual(3, result.ExitCode, Encoding.UTF8.GetString(result.StandardError));
        AssertNothingSent(result, receiver);
        Assert.IsEmpty(result.Exchanges, "no connection or channel is opened");
    }

    [TestMethod]
    [SpecRequirement("Syslog:case-C3")]
    public async Task TcpToAClosedPort_EndsWithExit7()
    {
        SyslogReferenceReceiver receiver = new();

        CurlRunResult result = await RunAsync(receiver, "tcp", ["-d", "hello", "--syslog-transport", "tcp", $"syslog://localhost:1/?{Fixed}"]);

        Assert.AreEqual(7, result.ExitCode, Encoding.UTF8.GetString(result.StandardError));
        AssertNothingSent(result, receiver);
    }

    [TestMethod]
    [SpecRequirement("Syslog:case-C4")]
    [DataRow("--tls-max", "1.2")]
    public Task UntrustedCertificate_EndsWithExit60AndTheReceiverDecryptsNothing(params string[] version) =>
        AssertUntrustedCertificateRefusedAsync(version);

    [TestMethod]
    [SpecRequirement("Syslog:case-C4")]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // The SslStream receiver cannot speak TLS 1.3 on macOS (BL-1176).
    public Task UntrustedCertificateOverTls13_EndsWithExit60AndTheReceiverDecryptsNothing() =>
        AssertUntrustedCertificateRefusedAsync("--tlsv1.3");

    private async Task AssertUntrustedCertificateRefusedAsync(params string[] version)
    {
        SyslogReferenceReceiver receiver = ReceiverFor("tls");

        CurlRunResult result = await RunAsync(receiver, "tls", ["-d", "hello", .. version, UrlFor("tls", Fixed)]);

        Assert.AreEqual(60, result.ExitCode, Encoding.UTF8.GetString(result.StandardError));
        Assert.HasCount(1, result.Exchanges, "curl connected");
        AssertNothingSent(result, receiver);
    }

    private static void AssertNothingSent(CurlRunResult result, SyslogReferenceReceiver receiver)
    {
        Assert.IsEmpty(result.StandardOutput);
        Assert.IsEmpty(receiver.Messages);
        Assert.IsEmpty(receiver.Refusals, string.Join('\n', receiver.Refusals));
        Assert.IsEmpty(receiver.StreamReceived);
    }

    private static SyslogReferenceReceiver ReceiverFor(string transport) =>
        new(transport == "tls" ? ReferenceCertificate.CreateSelfSigned("localhost") : null);

    private static string[] OptionsFor(string transport) => transport switch
    {
        "tcp" => ["--syslog-transport", "tcp"],
        "tls" => ["-k"],
        _ => [],
    };

    private static string UrlFor(string transport, string query) => $"{(transport == "tls" ? "syslogs" : "syslog")}://localhost/?{query}";

    // A TLS route here is plain TCP: the receiver runs the handshake itself.
    private static Task<CurlRunResult> RunAsync(SyslogReferenceReceiver receiver, string transport, string[] arguments)
    {
        ReferenceRoute route = transport switch
        {
            "udp" => ReferenceRoute.Udp(514, receiver),
            "tcp" => ReferenceRoute.Tcp(514, receiver),
            _ => ReferenceRoute.Tcp(6514, receiver),
        };
        return ExtendedConformanceHarness.RunAsync(InProcessCurl.RunAsync, [route], ["-sS", .. arguments]);
    }
}
