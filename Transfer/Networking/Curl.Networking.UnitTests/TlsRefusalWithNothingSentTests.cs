namespace Curl.Networking;

/// <summary>
/// BL-7631: a refused handshake's lost receive is <c>Recv failure: Connection was aborted</c> once something was sent, and
/// <c>Connection was reset</c> with nothing sent, as when curl 8.24.0 waits for an <c>imaps</c> greeting.
/// </summary>
[TestClass]
public sealed class TlsRefusalWithNothingSentTests
{
    private const string Aborted = "Recv failure: Connection was aborted";

    private const string Reset = "Recv failure: Connection was reset";

    private const string Status = "schannel: failed to read data from server: SEC_E_DECRYPT_FAILURE (0x80090330) - unused";

    [TestMethod]
    [DataRow(Aborted, false, Reset)]
    [DataRow(Aborted, true, Aborted)]
    [DataRow(Status, false, Status)]
    public void SchannelReceiveTextAfter_NothingSent_WordsAnAbortedReceiveAsReset(string text, bool sentAnything, string expected)
    {
        var worded = TlsFailureMessages.SchannelReceiveTextAfter(text, sentAnything);

        Assert.AreEqual(expected, worded);
        Assert.AreEqual(expected != Status, TlsFailureMessages.IsReceiveFailure(worded));
    }
}
