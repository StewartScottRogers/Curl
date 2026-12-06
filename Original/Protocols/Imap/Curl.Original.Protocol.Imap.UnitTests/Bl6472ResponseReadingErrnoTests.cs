namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Pins BL-6472: an IMAP reply that cannot be read says <c>(errno: 115)</c> on Linux, measured with curl 8.23.0
/// in <c>i81b4u/byo-curl:8.23.0-2026120101</c> against a PowerShell mock that closes after the first command,
/// and <c>(errno: 0)</c> on Windows (System32 curl 8.23.0). macOS's 36 is that platform's <c>EINPROGRESS</c>
/// and was not measured.
/// </summary>
[TestClass]
public sealed class Bl6472ResponseReadingErrnoTests
{
    [TestMethod]
    public void ResponseReadingFailedWithErrno_Windows_SaysErrnoZero() =>
        Assert.AreEqual("response reading failed (errno: 0)", ImapSessionMessages.ResponseReadingFailedWithErrno(true, false));

    [TestMethod]
    public void ResponseReadingFailedWithErrno_Linux_SaysErrno115() =>
        Assert.AreEqual("response reading failed (errno: 115)", ImapSessionMessages.ResponseReadingFailedWithErrno(false, false));

    [TestMethod]
    public void ResponseReadingFailedWithErrno_MacOs_SaysErrno36() =>
        Assert.AreEqual("response reading failed (errno: 36)", ImapSessionMessages.ResponseReadingFailedWithErrno(false, true));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void ResponseReadingFailed_OnWindows_SaysErrnoZero() =>
        Assert.AreEqual("response reading failed (errno: 0)", ImapSessionMessages.ResponseReadingFailed);

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public void ResponseReadingFailed_OnLinux_SaysErrno115() =>
        Assert.AreEqual("response reading failed (errno: 115)", ImapSessionMessages.ResponseReadingFailed);
}