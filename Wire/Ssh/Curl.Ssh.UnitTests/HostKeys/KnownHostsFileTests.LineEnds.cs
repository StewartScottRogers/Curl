using Curl.Ssh.Fakes;

namespace Curl.Ssh.HostKeys;

/// <summary>
/// Pins how a known-hosts file's CR LF line ends read, as measured with curl 8.24.0 (STD-577, ADR-2012): Windows
/// reads the file in text mode, which turns CR LF into LF and leaves any other CR; elsewhere the CR belongs to the line.
/// </summary>
public sealed partial class KnownHostsFileTests
{
    private const string MatchingEntry = "[127.0.0.1]:2222 ecdsa-sha2-nistp256 " + HostKeyBase64;

    [TestMethod]
    [DataRow(MatchingEntry + "\n", KnownHostsCheck.Match, KnownHostsCheck.Match, DisplayName = "LF")]
    [DataRow(MatchingEntry + "\r\n", KnownHostsCheck.Match, KnownHostsCheck.Mismatch, DisplayName = "CR LF")]
    [DataRow(MatchingEntry + " comment\r\n", KnownHostsCheck.Match, KnownHostsCheck.Match, DisplayName = "CR LF after a comment")]
    [DataRow("\r\n" + MatchingEntry + "\n", KnownHostsCheck.Match, KnownHostsCheck.NotFound, DisplayName = "a blank CR LF line first")]
    [DataRow("# c\r\n" + MatchingEntry + "\n", KnownHostsCheck.Match, KnownHostsCheck.Match, DisplayName = "a CR LF comment line first")]
    [DataRow(MatchingEntry + "\r\n" + MatchingEntry + "\n", KnownHostsCheck.Match, KnownHostsCheck.Match, DisplayName = "CR LF, then LF")]
    [DataRow(MatchingEntry + "\r", KnownHostsCheck.Mismatch, KnownHostsCheck.Mismatch, DisplayName = "a last CR without LF")]
    public async Task LoadAsync_LineEnds_ReadAsEachPlatformsCurlReadsThem(string text, object inTextMode, object elsewhere)
    {
        InMemoryKeyFileSystem files = new(new Dictionary<string, string> { ["kh"] = text });

        KnownHostsFile onWindows = await KnownHostsFile.LoadAsync(files, "kh", readsInTextMode: true, CancellationToken.None);
        KnownHostsFile offWindows = await KnownHostsFile.LoadAsync(files, "kh", readsInTextMode: false, CancellationToken.None);

        Assert.AreEqual(inTextMode, onWindows.Check(Host, Port, HostKey));
        Assert.AreEqual(elsewhere, offWindows.Check(Host, Port, HostKey));
    }
}
