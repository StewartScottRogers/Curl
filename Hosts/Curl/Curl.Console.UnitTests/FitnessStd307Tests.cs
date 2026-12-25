using System.Text;
using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins STD-307 (BL-6439): <c>-O -J</c> without <c>-L</c> names the file after a 3xx response's
/// <c>Location</c> header, as curl 8.23.0 does. Measured 2026-12-05 with System32 curl 8.23.0
/// against a loopback server answering <c>HTTP/1.1 302 F</c>, <c>Location: /x/loc.txt</c> and
/// the body <c>hi</c>: stdout <c>loc.txt</c>, the file <c>loc.txt</c> holding <c>hi</c>, exit 0;
/// a <c>Location</c> that names no file, such as <c>/</c>, leaves the name the URL gave
/// (curl 8.24.0 on Windows and Linux, measured 2026-12-23, BL-7153).
/// </summary>
[TestClass]
public sealed class FitnessStd307Tests
{
    private const string Host = "http://127.0.0.1:18307";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem outputFiles = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private string WrittenNames => string.Join(", ", outputFiles.Written.Keys.Order(StringComparer.Ordinal));

    private static string Redirect(string location, string extraHeader = "") =>
        $"HTTP/1.1 302 F\r\nLocation: {location}\r\n{extraHeader}Content-Length: 2\r\n\r\nhi";

    [TestMethod]
    public async Task RunAsync_RemoteHeaderNameWithoutFollowingA302_NamesTheFileAfterTheLocation()
    {
        int exitCode = await RunAsync(Redirect("/x/loc.txt"), "-sS", "-O", "-J", "-w", "%{filename_effective}", Host + "/raw/q.bin");

        Diagnostics.Assert("exit code / stdout / files", "0 / loc.txt / loc.txt", $"{exitCode} / {Output} / {WrittenNames}");
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("loc.txt", Output);
        Assert.AreEqual("loc.txt", WrittenNames);
        Assert.AreEqual("hi", Encoding.Latin1.GetString(outputFiles.Written["loc.txt"].ToArray()));
    }

    [TestMethod]
    public async Task RunAsync_RemoteHeaderNameWithAContentDispositionAndALocation_KeepsTheContentDispositionName()
    {
        int exitCode = await RunAsync(Redirect("/x/loc.txt", "Content-Disposition: attachment; filename=\"cd.txt\"\r\n"), "-sS", "-O", "-J", Host + "/raw/q.bin");

        Diagnostics.Assert("exit code / files", "0 / cd.txt", $"{exitCode} / {WrittenNames}");
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("cd.txt", WrittenNames);
    }

    [TestMethod]
    public async Task RunAsync_RemoteHeaderNameWithALocationOnA200_KeepsTheUrlName()
    {
        int exitCode = await RunAsync("HTTP/1.1 200 OK\r\nLocation: /x/loc.txt\r\nContent-Length: 2\r\n\r\nhi", "-sS", "-O", "-J", Host + "/raw/q.bin");

        Diagnostics.Assert("exit code / files", "0 / q.bin", $"{exitCode} / {WrittenNames}");
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("q.bin", WrittenNames);
    }

    [TestMethod]
    [DataRow("/")]
    [DataRow("/x/")]
    [DataRow("?q=1")]
    [DataRow("")]
    [DataRow("/x\\")]
    [DataRow("/x/.")]
    [DataRow("/x/..")]
    [DataRow("..?q")]
    public async Task RunAsync_RemoteHeaderNameWithALocationThatNamesNothing_KeepsTheUrlName(string location)
    {
        int exitCode = await RunAsync(Redirect(location), "-sS", "-O", "-J", "-w", "%{filename_effective}|%{exitcode}", Host + "/raw/q.bin");

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("q.bin|0", Output);
        Assert.AreEqual("q.bin", WrittenNames);
    }

    [TestMethod]
    public async Task RunAsync_RemoteHeaderNameWithALocationThatIsAHostOnly_NamesTheFileAfterTheHost()
    {
        int exitCode = await RunAsync(Redirect("http://h.example"), "-sS", "-O", "-J", Host + "/raw/q.bin");

        Diagnostics.Assert("exit code / files", "0 / h.example", $"{exitCode} / {WrittenNames}");
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("h.example", WrittenNames);
    }

    private string Output => Encoding.Latin1.GetString(standardOutput.ToArray());

    private async Task<int> RunAsync(string response, params string[] arguments)
    {
        ScriptedConnector server = new([Encoding.Latin1.GetBytes(response)]);
        HttpProtocolHandler http = new(server, new BasicAndBearerAuthenticator(CredentialEncoding.CommandLineText));
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));
        Diagnostics.Arrange("scripted response", response.Replace("\r\n", "\n", StringComparison.Ordinal));
        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await new CurlCommandRunner(
                    _ => new TransferDispatch(new ProtocolDispatcher([http])),
                    outputFiles,
                    outputFiles,
                    standardOutput,
                    standardError,
                    new MemoryStream(),
                    false,
                    outputPaths: outputFiles)
                .RunAsync(arguments);
        }

        Diagnostics.Act("stdout", Output);
        Diagnostics.Act("stderr", Encoding.UTF8.GetString(standardError.ToArray()));
        Diagnostics.Act("files written (sorted)", WrittenNames);
        return exitCode;
    }
}
