namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins BL-6472 as STD-513 corrected it: an FTP reply that cannot be read says <c>(errno: 11)</c> on Linux, measured
/// with curl 8.24.0 (<c>curlimages/curl:8.24.0</c> and <c>i81b4u/byo-curl:8.24.0-2026121601</c>) against a PowerShell
/// mock that closes at the greeting, at <c>PWD</c> and after the first transfer; curl 8.23.0 said 115, the
/// <c>EINPROGRESS</c> of its connect, and 8.24.0's last receive leaves <c>EAGAIN</c>. Windows says <c>(errno: 0)</c>
/// (System32 curl 8.23.0). macOS's 35 is that platform's <c>EAGAIN</c> and was not measured.
/// </summary>
[TestClass]
public sealed class Bl6472ResponseReadingErrnoTests
{
    [TestMethod]
    public void ResponseReadingFailedWithErrno_Windows_SaysErrnoZero() =>
        Assert.AreEqual("response reading failed (errno: 0)", FtpTransferMessages.ResponseReadingFailedWithErrno(true, false));

    [TestMethod]
    public void ResponseReadingFailedWithErrno_Linux_SaysErrno11() =>
        Assert.AreEqual("response reading failed (errno: 11)", FtpTransferMessages.ResponseReadingFailedWithErrno(false, false));

    [TestMethod]
    public void ResponseReadingFailedWithErrno_MacOs_SaysErrno35() =>
        Assert.AreEqual("response reading failed (errno: 35)", FtpTransferMessages.ResponseReadingFailedWithErrno(false, true));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void ResponseReadingFailed_OnWindows_SaysErrnoZero() =>
        Assert.AreEqual("response reading failed (errno: 0)", FtpTransferMessages.ResponseReadingFailed);

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public void ResponseReadingFailed_OnLinux_SaysErrno11() =>
        Assert.AreEqual("response reading failed (errno: 11)", FtpTransferMessages.ResponseReadingFailed);
}
