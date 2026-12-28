namespace Curl.Ssh.HostKeys;

/// <summary>Pins that a byte order mark stays part of the first host name (STD-577, BL-7054).</summary>
public sealed partial class KnownHostsFileTests
{
    [TestMethod]
    public async Task LoadAsync_AFileStartingWithAByteOrderMark_DoesNotFindTheFirstHost()
    {
        FakeFileSystem fileSystem = new($"\uFEFF[127.0.0.1]:2222 ecdsa-sha2-nistp256 {HostKeyBase64}\n");

        KnownHostsFile file = await KnownHostsFile.LoadAsync(fileSystem, "known_hosts", readsInTextMode: false, CancellationToken.None);

        Assert.AreEqual(KnownHostsCheck.NotFound, file.Check(Host, Port, HostKey));
    }
}
