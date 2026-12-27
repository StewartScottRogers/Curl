using System.Text;
using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.MessagingStreams;
using static Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.MessagingStreams.TransferSurfaceCaseRun;

namespace Curl.Conformance.Extended.UnitTests.CurlSurface.Transfer.Syslog;

/// <summary>curl's transfer options for <c>syslog</c> and <c>syslogs</c> (<c>CurlSurface-Transfer-Syslog.md</c>).</summary>
[TestClass]
public sealed class SyslogTransferSurfaceCases
{
    private const string Url = "syslog://localhost/";

    private const string SecureUrl = "syslogs://localhost/";

    [TestMethod]
    [SpecRequirement("CurlSurface:Verbose-Syslog-1")]
    public async Task Verbose_Datagram_WritesTheConnectionLineToStandardError()
    {
        CurlRunResult result = await RunAsync(Udp(), "-sS", "-v", "-d", "x", Url);

        AssertVerboseRun(result, "CurlSurface:Verbose-Syslog-1", "manual: -v", string.Empty, "* Established connection to localhost (127.0.0.1 port 514) from ");
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:Output-Syslog-1")]
    [SpecRequirement("CurlSurface:RemoteName-Syslog-1")]
    [DataRow("CurlSurface:Output-Syslog-1", "-o", "sent.txt")]
    [DataRow("CurlSurface:RemoteName-Syslog-1", "--remote-name", "curl_response")]
    public async Task OutputOption_WritesNoReplyBecauseSyslogHasNone(string requirement, string option, string name)
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            string[] output = option == "-o" ? ["-o", Path.Combine(directory, name)] : ["--output-dir", directory, option];

            CurlRunResult result = await RunAsync(Udp(), ["-sS", "-d", "x", .. output, Url]);

            AssertRun(result, requirement, $"manual: {option}", 0, string.Empty, string.Empty);
            Assert.AreEqual(0, Directory.EnumerateFiles(directory).Sum(file => new FileInfo(file).Length), requirement);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:WriteOut-Syslog-1")]
    public async Task WriteOut_SentMessage_WritesEveryVariable()
    {
        CurlRunResult result = await RunAsync(Udp(), "-sS", "-d", "x", "-w", WriteOutFormat, Url);

        string written = Encoding.UTF8.GetString(result.StandardOutput);
        StringAssert.StartsWith(written, $"0||{Url}|{Url}|syslog|127.0.0.1|514|0|", StringComparison.Ordinal);
        Assert.AreEqual(0, result.ExitCode);
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:Fail-Syslog-1")]
    [SpecRequirement("CurlSurface:FailWithBody-Syslog-1")]
    [SpecRequirement("CurlSurface:MaxTime-Syslog-1")]
    [DataRow("CurlSurface:Fail-Syslog-1", "--fail")]
    [DataRow("CurlSurface:FailWithBody-Syslog-1", "--fail-with-body")]
    [DataRow("CurlSurface:MaxTime-Syslog-1", "--max-time=2")]
    public async Task OptionThatNeedsAReply_ChangesNothing(string requirement, string option)
    {
        string[] options = option.Split('=');

        CurlRunResult result = await RunAsync(Udp(), ["-sS", "-d", "x", .. options, Url]);

        AssertRun(result, requirement, $"manual: {options[0]}", 0, string.Empty, string.Empty);
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:connection-refused-syslog-1")]
    public async Task TcpToAPortNothingAnswers_EndsWithExit7()
    {
        CurlRunResult result = await RunAsync(Udp(), "-sS", "-d", "x", "--syslog-transport", "tcp", "syslog://localhost:1/");

        AssertRun(result, "CurlSurface:connection-refused-syslog-1", "manual: EXIT CODES 7", 7, string.Empty, "curl: (7) Failed to connect to localhost:1 after 0 ms: Could not connect to server\n");
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:unresolvable-host-syslog-1")]
    public async Task UnresolvableHost_EndsWithExit6()
    {
        CurlRunResult result = await RunAsync(Udp(), "-sS", "-d", "x", "syslog://nohost.invalid/");

        AssertRun(result, "CurlSurface:unresolvable-host-syslog-1", "manual: EXIT CODES 6", 6, string.Empty, "curl: (6) Could not resolve host: nohost.invalid\n");
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:url-bad-port-syslog-1")]
    [SpecRequirement("CurlSurface:url-bad-percent-encoding-syslog-1")]
    [SpecRequirement("CurlSurface:url-space-syslog-1")]
    [SpecRequirement("CurlSurface:show-error-syslog-1")]
    [DataRow("CurlSurface:url-bad-port-syslog-1", "localhost:99999", "Port number was not a decimal number between 0 and 65535")]
    [DataRow("CurlSurface:url-bad-percent-encoding-syslog-1", "local%zzhost", "Bad hostname")]
    [DataRow("CurlSurface:url-space-syslog-1", "local host", "Bad hostname")]
    [DataRow("CurlSurface:show-error-syslog-1", "localhost:99999", "Port number was not a decimal number between 0 and 65535")]
    public async Task MalformedUrl_EndsWithExit3AndCurlsReason(string requirement, string authority, string reason)
    {
        CurlRunResult result = await RunAsync(Udp(), "-s", "-S", "-d", "x", $"syslog://{authority}/");

        AssertRun(result, requirement, "manual: EXIT CODES 3, -S", 3, string.Empty, $"curl: (3) URL rejected: {reason}\n");
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:silent-syslog-1")]
    public async Task Silent_MalformedUrl_WritesNothing()
    {
        CurlRunResult result = await RunAsync(Udp(), "-s", "-d", "x", "syslog://localhost:99999/");

        AssertRun(result, "CurlSurface:silent-syslog-1", "manual: -s", 3, string.Empty, string.Empty);
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:Verbose-Syslogs-1")]
    public async Task Verbose_OverTls_WritesTheConnectionLineToStandardError()
    {
        CurlRunResult result = await RunAsync(Tls(), "-sS", "-v", "-d", "x", SecureUrl);

        AssertVerboseRun(result, "CurlSurface:Verbose-Syslogs-1", "manual: -v", string.Empty, "* Established connection to localhost (127.0.0.1 port 6514) from ");
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:Output-Syslogs-1")]
    [SpecRequirement("CurlSurface:RemoteName-Syslogs-1")]
    [DataRow("CurlSurface:Output-Syslogs-1", "-o", "sent.txt")]
    [DataRow("CurlSurface:RemoteName-Syslogs-1", "--remote-name", "curl_response")]
    public async Task OutputOption_OverTls_WritesNoReplyBecauseSyslogHasNone(string requirement, string option, string name)
    {
        string directory = CreateTemporaryDirectory();
        try
        {
            string[] output = option == "-o" ? ["-o", Path.Combine(directory, name)] : ["--output-dir", directory, option];

            CurlRunResult result = await RunAsync(Tls(), ["-sS", "-d", "x", .. output, SecureUrl]);

            AssertRun(result, requirement, $"manual: {option}", 0, string.Empty, string.Empty);
            Assert.AreEqual(0, Directory.EnumerateFiles(directory).Sum(file => new FileInfo(file).Length), requirement);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:WriteOut-Syslogs-1")]
    public async Task WriteOut_OverTls_WritesEveryVariable()
    {
        CurlRunResult result = await RunAsync(Tls(), "-sS", "-d", "x", "-w", WriteOutFormat, SecureUrl);

        string written = Encoding.UTF8.GetString(result.StandardOutput);
        StringAssert.StartsWith(written, $"0||{SecureUrl}|{SecureUrl}|syslogs|127.0.0.1|6514|0|", StringComparison.Ordinal);
        Assert.AreEqual(0, result.ExitCode);
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:Fail-Syslogs-1")]
    [SpecRequirement("CurlSurface:FailWithBody-Syslogs-1")]
    [SpecRequirement("CurlSurface:MaxTime-Syslogs-1")]
    [DataRow("CurlSurface:Fail-Syslogs-1", "--fail")]
    [DataRow("CurlSurface:FailWithBody-Syslogs-1", "--fail-with-body")]
    [DataRow("CurlSurface:MaxTime-Syslogs-1", "--max-time=2")]
    public async Task OptionThatNeedsAReply_OverTls_ChangesNothing(string requirement, string option)
    {
        string[] options = option.Split('=');

        CurlRunResult result = await RunAsync(Tls(), ["-sS", "-d", "x", .. options, SecureUrl]);

        AssertRun(result, requirement, $"manual: {options[0]}", 0, string.Empty, string.Empty);
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:connection-refused-syslogs-1")]
    public async Task TlsToAPortNothingAnswers_EndsWithExit7()
    {
        CurlRunResult result = await RunAsync(Tls(), "-sS", "-d", "x", "syslogs://localhost:1/");

        AssertRun(result, "CurlSurface:connection-refused-syslogs-1", "manual: EXIT CODES 7", 7, string.Empty, "curl: (7) Failed to connect to localhost:1 after 0 ms: Could not connect to server\n");
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:unresolvable-host-syslogs-1")]
    public async Task UnresolvableHost_OverTls_EndsWithExit6()
    {
        CurlRunResult result = await RunAsync(Tls(), "-sS", "-d", "x", "syslogs://nohost.invalid/");

        AssertRun(result, "CurlSurface:unresolvable-host-syslogs-1", "manual: EXIT CODES 6", 6, string.Empty, "curl: (6) Could not resolve host: nohost.invalid\n");
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:url-bad-port-syslogs-1")]
    [SpecRequirement("CurlSurface:url-bad-percent-encoding-syslogs-1")]
    [SpecRequirement("CurlSurface:url-space-syslogs-1")]
    [SpecRequirement("CurlSurface:show-error-syslogs-1")]
    [DataRow("CurlSurface:url-bad-port-syslogs-1", "localhost:99999", "Port number was not a decimal number between 0 and 65535")]
    [DataRow("CurlSurface:url-bad-percent-encoding-syslogs-1", "local%zzhost", "Bad hostname")]
    [DataRow("CurlSurface:url-space-syslogs-1", "local host", "Bad hostname")]
    [DataRow("CurlSurface:show-error-syslogs-1", "localhost:99999", "Port number was not a decimal number between 0 and 65535")]
    public async Task MalformedSecureUrl_EndsWithExit3AndCurlsReason(string requirement, string authority, string reason)
    {
        CurlRunResult result = await RunAsync(Tls(), "-s", "-S", "-d", "x", $"syslogs://{authority}/");

        AssertRun(result, requirement, "manual: EXIT CODES 3, -S", 3, string.Empty, $"curl: (3) URL rejected: {reason}\n");
    }

    [TestMethod]
    [SpecRequirement("CurlSurface:silent-syslogs-1")]
    public async Task Silent_MalformedSecureUrl_WritesNothing()
    {
        CurlRunResult result = await RunAsync(Tls(), "-s", "-d", "x", "syslogs://localhost:99999/");

        AssertRun(result, "CurlSurface:silent-syslogs-1", "manual: -s", 3, string.Empty, string.Empty);
    }

    private static TransferSurfaceRoute Udp() => TransferSurfaceRoute.Udp(514, () => new SilentCollector());

    private static TransferSurfaceRoute Tls() => TransferSurfaceRoute.Tls(6514, () => new ReadingCollector());

    private sealed class ReadingCollector : IReferenceServer
    {
        public async Task ServeAsync(ReferenceConnection connection, CancellationToken cancellationToken)
        {
            byte[] buffer = new byte[256];
            while (await connection.ReadAsync(buffer, cancellationToken) > 0)
            {
            }
        }
    }

    private sealed class SilentCollector : IDatagramReferenceServer
    {
        public IReadOnlyList<ReadOnlyMemory<byte>> Answer(ReadOnlyMemory<byte> datagram) => [];
    }
}
