namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins BL-6473: a POP3 reply that cannot be read says <c>(errno: 11)</c> on Linux, as curl 8.24.0's OpenSSL builds print
/// it (STD-584), and <c>(errno: 0)</c> on Windows (System32 curl 8.23.0). macOS's 36 was not measured.
/// </summary>
[TestClass]
public sealed class Bl6473ResponseReadingErrnoTests
{
    [TestMethod]
    public void ResponseReadingFailedWithErrno_Windows_SaysErrnoZero() =>
        Assert.AreEqual("response reading failed (errno: 0)", Pop3SessionMessages.ResponseReadingFailedWithErrno(true, false));

    [TestMethod]
    public void ResponseReadingFailedWithErrno_Linux_SaysErrno11() =>
        Assert.AreEqual("response reading failed (errno: 11)", Pop3SessionMessages.ResponseReadingFailedWithErrno(false, false));

    [TestMethod]
    public void ResponseReadingFailedWithErrno_MacOs_SaysErrno36() =>
        Assert.AreEqual("response reading failed (errno: 36)", Pop3SessionMessages.ResponseReadingFailedWithErrno(false, true));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void ResponseReadingFailed_OnWindows_SaysErrnoZero() =>
        Assert.AreEqual("response reading failed (errno: 0)", Pop3SessionMessages.ResponseReadingFailed);

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public void ResponseReadingFailed_OnLinux_SaysErrno11() =>
        Assert.AreEqual("response reading failed (errno: 11)", Pop3SessionMessages.ResponseReadingFailed);
}
