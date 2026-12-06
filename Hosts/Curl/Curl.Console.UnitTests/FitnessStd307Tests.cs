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
/// for <c>Location: /</c> an empty name, no file, exit 23 and
/// <c>curl: (23) client returned ERROR on write of 2 bytes</c>.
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
    public async Task RunAsync_RemoteHeaderNameWithALocationThatNamesNothing_FailsWithExit23AndWritesNoFile(string location)
    {
        int exitCode = await RunAsync(Redirect(location), "-sS", "-O", "-J", "-w", "%{filename_effective}|%{exitcode}", Host + "/raw/q.bin");

        Diagnostics.Assert("exit code / stdout / files", "23 / |23 / (none)", $"{exitCode} / {Output} / {WrittenNames}");
        Assert.AreEqual(23, exitCode);
        Assert.AreEqual("|23", Output);
        Assert.AreEqual(string.Empty, WrittenNames);
        Assert.AreEqual("curl: (23) client returned ERROR on write of 2 bytes", standardError.Length == 0 ? string.Empty : Encoding.UTF8.GetString(standardError.ToArray()).Trim());
    }

    [TestMethod]
    public async Task RunAsync_RemoteHeaderNameWithALocationThatIsAHostOnly_NamesTheFileAfterTheHost()
    {
        int exitCode = await RunAsync(Redirect("http://h.example"), "-sS", "-O", "-J", Host + "/raw/q.bin");

        Diagnostics.Assert("exit code / files", "0 / h.example", $"{exitCode} / {WrittenNames}");
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("h.example", WrittenNames);
    }

    [TestMethod]
    public async Task RenameBeforeOpenToNothing_OpenFile_KeepsItsName()
    {
        InMemoryFileSystem files = new();
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate);
        await output.WriteAsync(Encoding.ASCII.GetBytes("body"));

        output.RenameBeforeOpenToNothing();
        await output.WriteAsync(Encoding.ASCII.GetBytes("more"));

        Diagnostics.Assert("output path", "u.txt", output.Path);
        Assert.AreEqual("u.txt", output.Path);
        Assert.IsNull(output.FailedWriteLength);
    }

    [TestMethod]
    public async Task RenameBeforeOpen_AfterNoName_OpensUnderTheLaterName()
    {
        InMemoryFileSystem files = new();
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate);
        output.RenameBeforeOpenToNothing();
        output.RenameBeforeOpen("later.txt");

        await output.WriteAsync(Encoding.ASCII.GetBytes("body"));

        Diagnostics.Assert("files", "later.txt", string.Join(", ", files.Written.Keys));
        Assert.AreEqual("later.txt", string.Join(", ", files.Written.Keys));
    }

    [TestMethod]
    public async Task TryOpenUnderNameAsync_AfterNoName_OpensUnderTheContentDispositionName()
    {
        InMemoryFileSystem files = new();
        DeferredOutputFileStream output = new(files, "u.txt", FileWriteMode.Truncate);
        output.RenameBeforeOpenToNothing();
        Assert.IsTrue(await output.TryOpenUnderNameAsync("cd.txt", 10, CancellationToken.None));

        await output.WriteAsync(Encoding.ASCII.GetBytes("body"));

        Diagnostics.Assert("files", "cd.txt", string.Join(", ", files.Written.Keys));
        Assert.AreEqual("cd.txt", string.Join(", ", files.Written.Keys));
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
