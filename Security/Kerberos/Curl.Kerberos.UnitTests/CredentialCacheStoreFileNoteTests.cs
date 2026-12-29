namespace Curl.Kerberos;

/// <summary>Checks how <see cref="CredentialCacheStore.FileNoteOf" /> names a cache's file.</summary>
[TestClass]
public sealed class CredentialCacheStoreFileNoteTests
{
    [TestMethod]
    [DataRow("FILE:/tmp/cache", " (filename: /tmp/cache)")]
    [DataRow("/tmp/cache", " (filename: /tmp/cache)")]
    [DataRow("DIR::/d/tkt2", " (filename: /d/tkt2)")]
    [DataRow("KCM:1000", "")]
    [DataRow("MEMORY:x", "")]
    public void FileNoteOf_NamesTheFileOfAFileOrDirectoryCacheOnly(string cacheName, string note) =>
        Assert.AreEqual(note, new CredentialCacheStore(new InMemoryKerberosFiles(), _ => null, () => 1000).FileNoteOf(cacheName));
}
