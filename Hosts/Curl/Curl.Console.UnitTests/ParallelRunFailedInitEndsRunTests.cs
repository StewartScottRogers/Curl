using System.Text;

using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins what curl 8.23.0 does under <c>-Z</c> with an <c>sftp</c> and an <c>scp</c> transfer that fail (BL-6228,
/// STD-268). Since curl 8.23.0 a missing known_hosts file no longer fails the transfer with exit 2 before it
/// connects (BL-6267, ADR-1536): the host-key check refuses it with exit 60, which ends nothing, so every
/// transfer reports its own result. A failure that does exit 2 (such as a failed key exchange) still ends the
/// run: the transfer queued beside it reports 42 and the run exits 2.
/// </summary>
[TestClass]
public sealed class ParallelRunFailedInitEndsRunTests
{
    private const string HostKeyRefused = "curl: (60) SSL peer certificate or SSH remote key was not OK";

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private string StandardOutputText => Encoding.UTF8.GetString(standardOutput.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public async Task RunAsync_SftpAndScpHostKeyRefusedUnderParallel_BothReportTheirOwnExit60AndTheRunExits60(int parallelMax)
    {
        RecordingProtocolHandler sftp = Handler("sftp", CurlExitCode.PeerFailedVerification);
        RecordingProtocolHandler scp = Handler("scp", CurlExitCode.PeerFailedVerification);

        int exitCode = await RunAsync(
            [sftp, scp],
            ["-Z", "--parallel-max", parallelMax.ToString(System.Globalization.CultureInfo.InvariantCulture), "-sS", "-w", "[%{exitcode}]\n", "-o", "o1", "-o", "o2", "sftp://h.test/x", "scp://h.test/x"]);

        Assert.AreEqual(60, exitCode);
        Assert.AreEqual("[60]\n[60]\n", StandardOutputText);
        Assert.AreEqual(2, StandardErrorText.Split(HostKeyRefused).Length - 1);
        Assert.DoesNotContain("(42)", StandardErrorText, StringComparison.Ordinal);
        Assert.HasCount(1, sftp.Contexts);
        Assert.HasCount(1, scp.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_HostKeyRefusedBesideAnotherTransferUnderParallel_TheOtherTransferStillCompletes()
    {
        RecordingProtocolHandler sftp = Handler("sftp", CurlExitCode.PeerFailedVerification);
        RecordingProtocolHandler http = Handler("http", CurlExitCode.Ok);

        await RunAsync(
            [sftp, http],
            ["-Z", "-sS", "-w", "[%{exitcode}]\n", "-o", "o1", "sftp://h.test/x", "--next", "-w", "[%{exitcode}]\n", "http://h.test/y"]);

        Assert.DoesNotContain("(42)", StandardErrorText, StringComparison.Ordinal);
        Assert.Contains("[60]\n", StandardOutputText, StringComparison.Ordinal);
        Assert.Contains("hi[0]\n", StandardOutputText, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task RunAsync_SftpFailedInitBeforeScpStarts_AbortsScpAsCriticalAndExits2()
    {
        RecordingProtocolHandler sftp = Handler("sftp", CurlExitCode.FailedInit);
        RecordingProtocolHandler scp = Handler("scp", CurlExitCode.Ok);

        int exitCode = await RunAsync(
            [sftp, scp],
            ["-Z", "-sS", "-w", "[%{exitcode}]\n", "-o", "o1", "-o", "o2", "sftp://h.test/x", "scp://h.test/x"]);

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual("[2]\n[42]\n", StandardOutputText);
        Assert.AreEqual("curl: (2) failed on purpose\ncurl: (42) Transfer aborted due to critical error in another transfer\n", StandardErrorText);
        Assert.HasCount(1, sftp.Contexts);
        Assert.IsEmpty(scp.Contexts);
    }

    private static RecordingProtocolHandler Handler(string scheme, CurlExitCode code) =>
        new(scheme, async context =>
        {
            if (code != CurlExitCode.Ok)
            {
                return TransferResult.Failure(code, code == CurlExitCode.PeerFailedVerification
                    ? "SSL peer certificate or SSH remote key was not OK"
                    : "failed on purpose");
            }

            await context.Output.WriteAsync("hi"u8.ToArray(), context.CancellationToken);
            return TransferResult.Success(2);
        });

    private Task<int> RunAsync(IProtocolHandler[] handlers, string[] arguments) =>
        new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher(handlers)),
                new InMemoryFileSystem(),
                new InMemoryFileSystem(),
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: true)
            .RunAsync(arguments);
}
