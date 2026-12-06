namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-321 (BL-6455): a custom <c>FETCH</c> or <c>UID FETCH</c> whose sequence set holds a <c>:</c>
/// or a <c>,</c> prints nothing, as curl 8.23.0's <c>is_custom_fetch_listing</c> filter does.
/// Measured on System32 curl 8.23.0 against the recorder's IMAP server answering FETCH with two
/// <c>* n FETCH (FLAGS (\Seen))</c> lines: <c>FETCH 1:2 FLAGS</c>, <c>FETCH 1,2 FLAGS</c>,
/// <c>UID FETCH 1:* FLAGS</c>, <c>fetch :1 FLAGS</c>, <c>FETCH 1: FLAGS</c> and <c>FETCH 1:</c> write
/// nothing (exit 0); <c>FETCH 1 FLAGS</c>, <c>FETCH * FLAGS</c> and <c>UID FETCH 1 FLAGS</c> write the lines.
/// </summary>
[TestClass]
public sealed class FitnessStd321Tests
{
    private const string FetchLine = "* 1 FETCH (FLAGS (\\Seen))";

    [TestMethod]
    [DataRow("FETCH 1:2 FLAGS", DisplayName = "FETCH 1:2 (measured)")]
    [DataRow("FETCH 1,2 FLAGS", DisplayName = "FETCH 1,2 (measured)")]
    [DataRow("fetch 1:1 FLAGS", DisplayName = "fetch 1:1 in lower case")]
    [DataRow("FETCH :1 FLAGS", DisplayName = "FETCH :1 no digits first (measured)")]
    [DataRow("FETCH 1: FLAGS", DisplayName = "FETCH 1: (measured)")]
    [DataRow("FETCH 1:", DisplayName = "FETCH 1: ending the command (measured)")]
    [DataRow("UID FETCH 1:* FLAGS", DisplayName = "UID FETCH 1:* (measured)")]
    [DataRow("uid fetch 1,2 FLAGS", DisplayName = "uid fetch 1,2 in lower case")]
    public void CustomWanted_FetchOverASequenceSetWithColonOrComma_WritesNothing(string command)
    {
        Assert.IsFalse(ImapListedResponses.CustomWanted(command)(FetchLine));
    }

    [TestMethod]
    [DataRow("FETCH 1 FLAGS", DisplayName = "FETCH 1 (measured)")]
    [DataRow("FETCH 1", DisplayName = "FETCH 1 ending the command")]
    [DataRow("FETCH * FLAGS", DisplayName = "FETCH * (measured)")]
    [DataRow("FETCH", DisplayName = "FETCH with no parameters")]
    [DataRow("FETCH  1:2 FLAGS", DisplayName = "FETCH 1:2 after two spaces")]
    public void CustomWanted_FetchWithoutAListingSequenceSet_WritesTheFetchLines(string command)
    {
        Assert.IsTrue(ImapListedResponses.CustomWanted(command)(FetchLine));
    }

    [TestMethod]
    [DataRow("UID FETCH 1 FLAGS", DisplayName = "UID FETCH 1 (measured)")]
    [DataRow("UID SEARCH 1:2", DisplayName = "UID SEARCH, not a FETCH")]
    [DataRow("UID", DisplayName = "UID with no parameters")]
    [DataRow("UID FETCH", DisplayName = "UID FETCH with nothing after it")]
    public void CustomWanted_UidCommandsThatAreNotAListingFetch_WriteEveryResponse(string command)
    {
        Assert.IsTrue(ImapListedResponses.CustomWanted(command)(FetchLine));
    }
}
