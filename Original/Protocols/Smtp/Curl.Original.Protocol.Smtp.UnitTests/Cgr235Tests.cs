namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins CGR-235 (ADR-0976): a failed SMTP response read reports <c>errno: 0</c> as curl 8.22.0 does on
/// Windows. BL-6456 (STD-322) found curl 8.23.0 on Linux prints <c>errno: 11</c> (curl 8.24.0, STD-584), so only Windows keeps 0.
/// </summary>
[TestClass]
public sealed class Cgr235Tests
{
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void ResponseReadingFailed_OnWindows_ReportsErrnoZero() =>
        StringAssert.EndsWith(SmtpSessionMessages.ResponseReadingFailed, "(errno: 0)");
}
