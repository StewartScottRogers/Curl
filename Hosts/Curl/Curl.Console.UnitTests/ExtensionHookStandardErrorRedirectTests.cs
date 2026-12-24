using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// What a transfer hook writes to <see cref="TransferHookServices.StandardError" />, as <c>--oauth2-pkce</c> writes its
/// sign-in address, follows <c>--stderr</c> (BL-7340, the Surly book's report of 2026-12-24).
/// </summary>
[TestClass]
public sealed class ExtensionHookStandardErrorRedirectTests
{
    private const string Notice = "open the sign-in address";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task RunAsync_WithoutStderr_AHooksNoticeGoesToStandardError()
    {
        Assert.AreEqual(0, await RunAsync());

        Assert.AreEqual(Notice + Environment.NewLine, Text(standardError));
        Assert.AreEqual(string.Empty, Text(standardOutput));
    }

    [TestMethod]
    public async Task RunAsync_StderrDash_AHooksNoticeGoesToStandardOutput()
    {
        Assert.AreEqual(0, await RunAsync("--stderr", "-"));

        Assert.AreEqual(Notice + Environment.NewLine, Text(standardOutput));
        Assert.AreEqual(string.Empty, Text(standardError));
    }

    [TestMethod]
    public async Task RunAsync_StderrFile_AHooksNoticeGoesToTheFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"curl-bl7340-{Guid.NewGuid():N}.txt");
        try
        {
            Assert.AreEqual(0, await RunAsync("--stderr", path));

            Assert.AreEqual(Notice + Environment.NewLine, await File.ReadAllTextAsync(path, TestContext.CancellationToken));
            Assert.AreEqual(string.Empty, Text(standardError));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string Text(MemoryStream stream) => Encoding.UTF8.GetString(stream.ToArray());

    private async Task<int> RunAsync(params string[] arguments) =>
        await CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                new ScriptedConnector([]),
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                extensionTransferHookActivators: [_ => new NoticeHook()])
            .RunAsync(["-sS", .. arguments, "http://127.0.0.1:20603/"]);

    /// <summary>A hook that writes its notice and answers the transfer itself, so nothing is sent.</summary>
    private sealed class NoticeHook : ITransferHook
    {
        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next) =>
            new(TransferResult.Success(0));

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context, TransferHookServices services, Func<ITransferContext, ValueTask<TransferResult>> next)
        {
            await services.StandardError.WriteLineAsync(Notice);
            return TransferResult.Success(0);
        }
    }
}
