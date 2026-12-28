using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Plugin;

/// <summary>
/// BL-7511: a helper takes the end of its input as the end of the upload, so when the upload cannot be read any further the helper
/// is ended with its input still open, and not waited for (ADR-2004).
/// </summary>
[TestClass]
public sealed class HelperUnreadableUploadTests
{
    [TestMethod]
    public async Task Execute_AnUploadThatFailsPartWay_EndsTheHelperWithoutClosingItsInput()
    {
        OpenInputHelperProcess helper = new();
        HelperProtocolHandler handler = new(new Dictionary<string, string> { ["demo"] = "curl-proto-demo" }, new ScriptedHelperProcessStarter(helper));

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("demo://h/p"),
            Output = new MemoryStream(),
            Upload = new CutOffStream(),
        });

        Assert.AreEqual((CurlExitCode.RecvError, "Failure talking to curl-proto-demo: cut off"), (result.ExitCode, result.ErrorMessage));
        Assert.AreEqual("capabilities\nput demo://h/p\npart", Encoding.UTF8.GetString(helper.Written.ToArray()));
        Assert.AreEqual((false, true), (helper.Written.IsClosed, helper.IsDisposed));
        Assert.AreEqual(0, helper.RepliesReadAfterTheUpload);
    }

    private sealed class CutOffStream() : MemoryStream("part"u8.ToArray())
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            int read = await base.ReadAsync(buffer, cancellationToken);
            return read > 0 ? read : throw new IOException("cut off");
        }
    }

    private sealed class ClosableStream : MemoryStream
    {
        public bool IsClosed { get; private set; }

        protected override void Dispose(bool disposing) => IsClosed = true;
    }

    private sealed class OpenInputHelperProcess : IHelperProcess
    {
        private readonly MemoryStream reply = new("put\n\nok\n"u8.ToArray());

        public ClosableStream Written { get; } = new();

        public Stream Input => Written;

        public Stream Output => reply;

        public bool IsDisposed { get; private set; }

        // Everything after the capabilities "put" and the empty line.
        public long RepliesReadAfterTheUpload => reply.Position - 5;

        public Task<int> WaitForExitAsync(CancellationToken cancellationToken) => Task.FromResult(0);

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
