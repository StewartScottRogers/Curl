using Curl.Original.Protocol.Telnet.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Telnet;

/// <summary>
/// Pins that a <c>telnet://</c> session whose upload read the read callback aborted
/// (<see cref="RequestBodyReadFailedException" /> with exit 42) ends with exit 42 and
/// <c>operation aborted by callback</c>, as curl 8.24.0's <c>telnet_do</c> does for
/// <c>CURL_READFUNC_ABORT</c> (upstream test1695, BL-6847).
/// </summary>
[TestClass]
public sealed class TelnetProtocolHandlerReadCallbackAbortTests
{
    [TestMethod]
    public async Task ExecuteAsync_UploadReadIsAbortedByTheCallback_EndsWithExit42AndTheAbortMessage()
    {
        var connection = new ScriptedConnection(new ScriptedRead(new byte[] { 0x68, 0x69 }));

        TransferResult result = await new TelnetProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)))
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("telnet://h/"),
                Output = new MemoryStream(),
                Upload = new AbortingUploadStream(),
            });

        Assert.AreEqual(CurlExitCode.AbortedByCallback, result.ExitCode);
        Assert.AreEqual("operation aborted by callback", result.ErrorMessage);
    }

    private sealed class AbortingUploadStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new RequestBodyReadFailedException(CurlExitCode.AbortedByCallback, "operation aborted by callback");

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
