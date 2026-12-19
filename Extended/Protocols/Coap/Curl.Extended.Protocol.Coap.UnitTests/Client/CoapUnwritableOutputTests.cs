using System.Text;
using Curl.Extended.Protocol.Coap.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Coap.Client;

/// <summary>EXT-223: an <c>-o</c> file that cannot be written ends a coap transfer with exit 23, as it does for every other protocol, not exit 2.</summary>
[TestClass]
public sealed class CoapUnwritableOutputTests
{
    [TestMethod]
    public async Task ExecuteAsync_OutputThatThrowsAnIOException_FailsWithExit23NamingTheByteCount()
    {
        var channel = new ScriptedDatagramChannel((_, sent) => [CoapProtocolHandlerTests.Piggybacked(sent, CoapCode.Content, Encoding.ASCII.GetBytes("hello"))]);
        TransferContext context = new() { Url = CurlUrl.Parse("coap://h/r"), Output = new UnwritableStream(), TimeProvider = new ImmediateTimeProvider() };

        TransferResult result = await CoapProtocolHandlerTests.Handler(channel).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("Failure writing output to destination, passed 5 returned 0", result.ErrorMessage);
    }

    private sealed class UnwritableStream : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("Could not create the output file.");
    }
}
