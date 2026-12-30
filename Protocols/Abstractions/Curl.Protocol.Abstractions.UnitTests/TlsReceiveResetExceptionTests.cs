using System.Net.Sockets;
using Curl.Testing;

namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="TlsReceiveResetException" /> and the lines a failed receive carries.</summary>
[TestClass]
public sealed class TlsReceiveResetExceptionTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void Constructor_KeepsTheSocketErrorAndCarriesTheLines()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        IOException failure = new("reset", new SocketException((int)SocketError.ConnectionReset));
        diagnostics.Arrange("failure", failure.Message);

        TlsReceiveResetException exception = new(failure, ["schannel: recv returned error 56"]);

        diagnostics.Act("message", exception.Message);
        Assert.AreEqual(failure.Message, exception.Message);
        Assert.AreSame(failure.InnerException, exception.InnerException);
        Assert.IsEmpty(exception.RefusedSendVerboseLines);
        Assert.IsNull(exception.RefusedSendRecordHeader);
        Assert.IsNull(((IReceiveFailureVerboseLines)new MissingCloseNotifyException("end")).RefusedSendRecordHeader);
        CollectionAssert.AreEqual((string[])["schannel: recv returned error 56"], exception.VerboseLines.ToArray());
        diagnostics.Assert("words", CurlSocketErrorText.ReceiveFailure(failure, isWindows: true), CurlSocketErrorText.ReceiveFailure(exception, isWindows: true));
        Assert.AreEqual(CurlSocketErrorText.ReceiveFailure(failure, isWindows: true), CurlSocketErrorText.ReceiveFailure(exception, isWindows: true));
    }

    [TestMethod]
    public void VerboseLines_OfAMissingCloseNotifyGivenNone_IsEmpty()
    {
        MissingCloseNotifyException exception = new("alert");

        TestDiagnostics.For(TestContext).Assert("lines", 0, exception.VerboseLines.Count);
        Assert.IsEmpty(exception.VerboseLines);
    }
}
