using System.Text;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Runs SMTP against a server that offers only <c>AUTH NTLM</c> through the production composition, as curl 8.24.0
/// does: <c>lib/curl_sasl.c</c> has no NTLM left, so the mechanism is not recognized, nothing is answered with a security
/// context and the transfer fails with exit 67 after the <c>EHLO</c> (BL-6743; curl 8.21.0 answered it with NTLM, BL-538).
/// </summary>
[TestClass]
public sealed class CurlCompositionSmtpNtlmDroppedTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_ServerOffersOnlyNtlm_SendsNoAuthAndMakesNoSecurityContext()
    {
        var tokens = new CountingContextFactory();
        var server = new ScriptedConnector([Encoding.ASCII.GetBytes("220 localhost ESMTP\r\n250-localhost\r\n250 AUTH NTLM\r\n"), Encoding.ASCII.GetBytes("221 Bye\r\n")]);
        Diagnostics.Arrange("command line arguments", "-sS -u u:p --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:18025/");

        (int exitCode, string[] lines) = await RunMailUploadAsync(server, tokens);

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("lines sent", string.Join(" | ", lines));
        Diagnostics.Assert("exit code", 67, exitCode);
        Assert.AreEqual(67, exitCode);
        Assert.AreEqual("EHLO mail.txt", lines[0]);
        Assert.IsFalse(lines.Any(line => line.StartsWith("AUTH", StringComparison.Ordinal)));
        Assert.AreEqual(0, tokens.Created);
    }

    private static async Task<(int ExitCode, string[] Lines)> RunMailUploadAsync(ScriptedConnector server, ISecurityContextFactory tokens)
    {
        string directory = Path.Combine(Path.GetTempPath(), $"curl-bl6743-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        string mail = Path.Combine(directory, "mail.txt");
        await System.IO.File.WriteAllBytesAsync(mail, Encoding.ASCII.GetBytes("Subject: t\r\n\r\nhello\r\n"));

        try
        {
            using MemoryStream standardOutput = new();
            using MemoryStream standardError = new();
            using MemoryStream standardInput = new();

            int exitCode = await CurlComposition
                .CreateRunner(
                    standardOutput,
                    standardError,
                    standardInput,
                    server,
                    new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                    securityContexts: tokens)
                .RunAsync(["-sS", "-u", "u:p", "--mail-from", "a@b", "--mail-rcpt", "c@d", "-T", mail, "smtp://127.0.0.1:18025/"]);

            return (exitCode, Encoding.ASCII.GetString(server.Written).Split("\r\n"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class CountingContextFactory : ISecurityContextFactory
    {
        public int Created { get; private set; }

        public ISecurityContext Create(SecurityContextRequest request)
        {
            Created++;
            throw new InvalidOperationException("No security context is made for a mechanism curl 8.24.0 does not know.");
        }
    }
}
