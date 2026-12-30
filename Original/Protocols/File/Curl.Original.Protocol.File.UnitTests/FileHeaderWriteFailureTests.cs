using System.Text;
using Curl.Original.Protocol.File.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.File;

/// <summary>
/// Pins how <see cref="FileProtocolHandler" /> words a header write that fails: a destination that says how many
/// bytes it took, one that only fails, and a cancelled one (BL-7621).
/// </summary>
[TestClass]
public sealed class FileHeaderWriteFailureTests
{
    private const string FileUrl = "file:///dir/f.txt";

    private static readonly string OsPath = "/dir/f.txt".Replace('/', Path.DirectorySeparatorChar);

    [TestMethod]
    public async Task ExecuteAsync_HeaderOutputTakesNoBytes_ReportsFailureWritingOutput()
    {
        TransferResult result = await ExecuteAsync(FaultingStream.FailingOnWriteAccepting(1, 0), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("Failure writing output to destination, passed 19 returned 0", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeaderWriteCancelledWithoutTheToken_ReportsTheHeaderWriteFailure()
    {
        CancellingStream headers = CancellingStream.Writing(1, StreamCancellationStyle.ThrownTaskCanceledException, null);

        TransferResult result = await ExecuteAsync(headers, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("client returned ERROR on write of 19 bytes", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeaderWriteCancelledByTheToken_Throws()
    {
        using CancellationTokenSource cancellation = new();
        CancellingStream headers = CancellingStream.Writing(1, StreamCancellationStyle.ThrownTaskCanceledException, cancellation);

        await Assert.ThrowsAsync<OperationCanceledException>(() => ExecuteAsync(headers, cancellation.Token));
    }

    private static async Task<TransferResult> ExecuteAsync(Stream headerOutput, CancellationToken cancellationToken)
    {
        FakeFileSystem fileSystem = new();
        fileSystem.AddFile(OsPath, Encoding.ASCII.GetBytes("body\n"));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(FileUrl),
            Output = new MemoryStream(),
            HeaderOutput = headerOutput,
            CancellationToken = cancellationToken,
        };

        return await new FileProtocolHandler(fileSystem).ExecuteAsync(context);
    }
}
