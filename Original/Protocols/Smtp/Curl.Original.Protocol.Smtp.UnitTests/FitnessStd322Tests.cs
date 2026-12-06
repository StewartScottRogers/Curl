namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins STD-322 (BL-6456): an SMTP reply that cannot be read says <c>(errno: 115)</c> on Linux, the
/// <c>EINPROGRESS</c> curl 8.23.0's OpenSSL build leaves from its non-blocking connect (measured in
/// <c>i81b4u/byo-curl:8.23.0-2026120101</c> against a PowerShell mock that closes after the end-of-data
/// mark, and after the greeting, <c>EHLO</c>, <c>MAIL</c>, <c>RCPT</c> and <c>DATA</c>: always 115),
/// and <c>(errno: 0)</c> on Windows (System32 curl 8.23.0). macOS's 36 is that platform's
/// <c>EINPROGRESS</c> and was not measured.
/// </summary>
[TestClass]
public sealed class FitnessStd322Tests
{
    [TestMethod]
    public void ResponseReadingFailedWithErrno_Windows_SaysErrnoZero() =>
        Assert.AreEqual("response reading failed (errno: 0)", SmtpSessionMessages.ResponseReadingFailedWithErrno(true, false));

    [TestMethod]
    public void ResponseReadingFailedWithErrno_Linux_SaysErrno115() =>
        Assert.AreEqual("response reading failed (errno: 115)", SmtpSessionMessages.ResponseReadingFailedWithErrno(false, false));

    [TestMethod]
    public void ResponseReadingFailedWithErrno_MacOs_SaysErrno36() =>
        Assert.AreEqual("response reading failed (errno: 36)", SmtpSessionMessages.ResponseReadingFailedWithErrno(false, true));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void ResponseReadingFailed_OnWindows_SaysErrnoZero() =>
        Assert.AreEqual("response reading failed (errno: 0)", SmtpSessionMessages.ResponseReadingFailed);

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public void ResponseReadingFailed_OnLinux_SaysErrno115() =>
        Assert.AreEqual("response reading failed (errno: 115)", SmtpSessionMessages.ResponseReadingFailed);
}
