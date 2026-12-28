using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Composition;

/// <summary>Pins the one place that holds an extended protocol's upload to its length at the start (BL-7511, ADR-2004).</summary>
[TestClass]
public sealed class StartLengthUploadProtocolHandlerTests
{
    private const string Shortfall = "client read function EOF fail, only 1/2 of needed bytes read";

    [TestMethod]
    public async Task ExecuteAsync_AHandlerThatReportsTheFailedReadAsItsOwn_IsExit26WithTheHandlersReport()
    {
        TransferReport report = new() { UploadSize = 7 };
        IProtocolHandler handler = StartLengthUploadProtocolHandler.Around(new CallbackHandler(async context =>
        {
            await Assert.ThrowsExactlyAsync<IOException>(() => context.Upload!.CopyToAsync(Stream.Null));
            return TransferResult.Failure(CurlExitCode.RecvError, "my own words", 3) with { Report = report };
        }));

        TransferResult result = await handler.ExecuteAsync(Uploading(new ShrunkStream()));

        Assert.AreEqual((CurlExitCode.ReadError, Shortfall, 3L), (result.ExitCode, result.ErrorMessage, result.BytesTransferred));
        Assert.AreSame(report, result.Report);
    }

    [TestMethod]
    public async Task ExecuteAsync_AHandlerThatLetsTheFailedReadThroughInAnotherException_IsExit26()
    {
        IProtocolHandler handler = StartLengthUploadProtocolHandler.Around(new CallbackHandler(async context =>
        {
            await Assert.ThrowsExactlyAsync<IOException>(() => context.Upload!.CopyToAsync(Stream.Null));
            throw new InvalidOperationException("hidden");
        }));

        TransferResult result = await handler.ExecuteAsync(Uploading(new ShrunkStream()));

        Assert.AreEqual((CurlExitCode.ReadError, Shortfall), (result.ExitCode, result.ErrorMessage));
    }

    [TestMethod]
    public async Task ExecuteAsync_AFailureThatIsNotTheUploads_StaysTheHandlers()
    {
        TransferResult refused = TransferResult.Failure(CurlExitCode.LoginDenied, "no");
        IProtocolHandler reporting = StartLengthUploadProtocolHandler.Around(new CallbackHandler(_ => Task.FromResult(refused)));
        IProtocolHandler throwing = StartLengthUploadProtocolHandler.Around(new CallbackHandler(_ => throw new InvalidOperationException("own")));

        Assert.AreEqual(refused, await reporting.ExecuteAsync(Uploading(new MemoryStream([1]))));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => throwing.ExecuteAsync(Uploading(new MemoryStream([1]))).AsTask());
    }

    [TestMethod]
    public async Task ExecuteAsync_NoLengthToHoldTheUploadTo_GivesTheHandlerTheTransferAsItIs()
    {
        ITransferContext? seen = null;
        TransferContext context = Uploading(null);
        IProtocolHandler handler = StartLengthUploadProtocolHandler.Around(new CallbackHandler(given =>
        {
            seen = given;
            return Task.FromResult(TransferResult.Success(0));
        }));

        await handler.ExecuteAsync(context);

        Assert.AreSame(context, seen);
    }

    [TestMethod]
    public async Task Around_KeepsSchemesAuthorizationRefusalAndTheChainEnd()
    {
        CallbackHandler plain = new(_ => Task.FromResult(TransferResult.Success(0)));

        IProtocolHandler wrapped = StartLengthUploadProtocolHandler.Around(plain);
        await wrapped.TransferChainFinishedAsync(null!, TransferResult.Success(0));

        CollectionAssert.AreEqual(new[] { "x" }, wrapped.SupportedSchemes.ToArray());
        Assert.AreEqual(1, plain.ChainsFinished);
        Assert.IsNotInstanceOfType<IAuthorizationRefusingProtocolHandler>(wrapped);
        Assert.IsInstanceOfType<IAuthorizationRefusingProtocolHandler>(StartLengthUploadProtocolHandler.Around(new RefusingHandler()));
    }

    [TestMethod]
    public void Create_HoldsEveryUploadButThoseOfTheFourThatCheckThemselves()
    {
        IEnumerable<string> unheld = ExtendedProtocolHandlers.Create(new ProtocolHandlerServices(null!, null!, null!, null!))
            .Select(handler => ((ControlCharacterEscapingProtocolHandler)handler).ExtensionHandler)
            .Where(handler => handler is not StartLengthUploadProtocolHandler)
            .Select(handler => handler.SupportedSchemes.Order(StringComparer.Ordinal).First())
            .Order(StringComparer.Ordinal);

        CollectionAssert.AreEqual(new[] { "abfs", "gs", "s3", "smb" }, unheld.ToArray());
    }

    private static TransferContext Uploading(Stream? upload) =>
        new() { Url = CurlUrl.Parse("s3://h/p"), Output = new MemoryStream(), Upload = upload };

    private class CallbackHandler(Func<ITransferContext, Task<TransferResult>> execute) : IProtocolHandler
    {
        public int ChainsFinished { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["x"];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context) => await execute(context);

        public ValueTask TransferChainFinishedAsync(ITransferContext first, TransferResult chainResult)
        {
            ChainsFinished++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RefusingHandler() : CallbackHandler(_ => Task.FromResult(TransferResult.Success(0))), IAuthorizationRefusingProtocolHandler;

    private sealed class ShrunkStream() : MemoryStream([1])
    {
        public override long Length => 2;
    }
}
