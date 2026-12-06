namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-321 (BL-6455, undone by BL-6475; ADR-1549): a custom <c>FETCH</c> or <c>UID FETCH</c> over a
/// sequence set holding a <c>:</c> or a <c>,</c> writes its untagged FETCH lines, as curl 8.18 and
/// Curl v0.4.0-preview.11 did. curl 8.22 and 8.23.0 write nothing for them (<c>is_custom_fetch_listing</c>,
/// an upstream regression); Curl deliberately deviates.
/// </summary>
[TestClass]
public sealed class FitnessStd321Tests
{
    private const string FetchLine = "* 1 FETCH (FLAGS (\\Seen))";

    [TestMethod]
    [DataRow("FETCH 1:2 FLAGS", DisplayName = "FETCH 1:2")]
    [DataRow("FETCH 1:* FLAGS", DisplayName = "FETCH 1:*")]
    [DataRow("FETCH 1,2 FLAGS", DisplayName = "FETCH 1,2")]
    [DataRow("fetch 1:1 FLAGS", DisplayName = "fetch 1:1 in lower case")]
    [DataRow("FETCH :1 FLAGS", DisplayName = "FETCH :1 no digits first")]
    [DataRow("FETCH 1: FLAGS", DisplayName = "FETCH 1:")]
    [DataRow("FETCH 1:", DisplayName = "FETCH 1: ending the command")]
    [DataRow("UID FETCH 1:* FLAGS", DisplayName = "UID FETCH 1:*")]
    [DataRow("uid fetch 1,2 FLAGS", DisplayName = "uid fetch 1,2 in lower case")]
    [DataRow("FETCH 1 FLAGS", DisplayName = "FETCH 1")]
    [DataRow("FETCH 1", DisplayName = "FETCH 1 ending the command")]
    [DataRow("FETCH * FLAGS", DisplayName = "FETCH *")]
    [DataRow("FETCH", DisplayName = "FETCH with no parameters")]
    [DataRow("FETCH  1:2 FLAGS", DisplayName = "FETCH 1:2 after two spaces")]
    [DataRow("UID FETCH 1 FLAGS", DisplayName = "UID FETCH 1")]
    [DataRow("UID SEARCH 1:2", DisplayName = "UID SEARCH, not a FETCH")]
    [DataRow("UID", DisplayName = "UID with no parameters")]
    [DataRow("UID FETCH", DisplayName = "UID FETCH with nothing after it")]
    public void CustomWanted_AnyFetchCommand_WritesTheFetchLines(string command)
    {
        Assert.IsTrue(ImapListedResponses.CustomWanted(command)(FetchLine));
    }
}
