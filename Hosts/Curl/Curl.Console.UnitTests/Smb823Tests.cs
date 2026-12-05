using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins BL-6189 (ADR-1528, decision 2) through <see cref="CurlCommandRunner" />: curl 8.23.0 dropped SMB, so with
/// extensions off <c>smb://</c> and <c>smbs://</c> are refused. Measured on the 8.23.0 Schannel reference on
/// 2026-12-02: <c>curl -sS smb://127.0.0.1:1/share/x</c> prints <c>curl: (1) Protocol "smb" not supported</c>
/// and exits 1.
/// </summary>
[TestClass]
public sealed class Smb823Tests
{
    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem files = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("smb")]
    [DataRow("smbs")]
    public async Task RunAsync_SmbUrl_ExitsOneNamingTheProtocolAsNotSupported(string scheme)
    {
        ScriptedConnector server = new([]);
        HttpProtocolHandler http = new(server, new BasicAndBearerAuthenticator(CredentialEncoding.ForPlatform(isWindows: false)));
        Diagnostics.Arrange("scheme", scheme);

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false)
            .RunAsync(["-sS", scheme + "://127.0.0.1:1/share/x"]);

        string stderr = Encoding.UTF8.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);
        Diagnostics.Assert("exit code", 1, exitCode);
        Diagnostics.Assert("stderr", $"curl: (1) Protocol \"{scheme}\" not supported\n", stderr);
        Assert.AreEqual(1, exitCode);
        Assert.AreEqual($"curl: (1) Protocol \"{scheme}\" not supported\n", stderr);
        Assert.AreEqual(0, standardOutput.Length);
        Assert.AreEqual(0, server.Written.Length);
    }
}
