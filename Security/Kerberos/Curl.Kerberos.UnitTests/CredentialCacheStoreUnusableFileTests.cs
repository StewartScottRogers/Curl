namespace Curl.Kerberos;

/// <summary>
/// Checks that a cache file <see cref="CredentialCacheStore" /> cannot use fails with the fault MIT 1.22.3 reports for
/// it (measured with curl 8.24.0, STD-552) and names the file.
/// </summary>
[TestClass]
public sealed class CredentialCacheStoreUnusableFileTests
{
    [TestMethod]
    [DataRow("", KerberosFileError.Truncated, DisplayName = "empty")]
    [DataRow("05", KerberosFileError.Truncated, DisplayName = "one byte")]
    [DataRow("05040005", KerberosFileError.Truncated, DisplayName = "header cut short")]
    [DataRow("0604", KerberosFileError.UnknownVersion, DisplayName = "not a cache")]
    [DataRow("05040000", KerberosFileError.EndOfCache, DisplayName = "no principal")]
    [DataRow("050400000000000 1", KerberosFileError.EndOfCache, DisplayName = "principal cut short")]
    public void Read_UnusableFile_FailsWithItsFaultAndPath(string hex, KerberosFileError expected)
    {
        InMemoryKerberosFiles files = new InMemoryKerberosFiles().Add("/tmp/cache", Convert.FromHexString(hex.Replace(" ", string.Empty, StringComparison.Ordinal)));

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(files).Read("FILE:/tmp/cache"));

        Assert.AreEqual(expected, failure.Error);
        Assert.AreEqual("/tmp/cache", failure.FilePath);
    }

    [TestMethod]
    public void Read_ADirectoryAsAFileCache_FailsAsTruncatedNamingIt()
    {
        InMemoryKerberosFiles files = new InMemoryKerberosFiles().AddDirectory("/tmp/dir", "other");

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(files).Read("/tmp/dir"));

        Assert.AreEqual(KerberosFileError.Truncated, failure.Error);
        Assert.AreEqual("/tmp/dir", failure.FilePath);
    }

    [TestMethod]
    [DataRow("FILE:/tmp/locked", "/tmp/locked")]
    [DataRow("DIR::/tmp/locked/tkt", "/tmp/locked/tkt")]
    public void Read_WhatTheUserMayNotRead_FailsAsAccessDeniedNamingIt(string cacheName, string path)
    {
        InMemoryKerberosFiles files = new();
        files.Refused.Add(path);

        KerberosFileException failure = Assert.ThrowsExactly<KerberosFileException>(() => Store(files).Read(cacheName));

        Assert.AreEqual(KerberosFileError.AccessDenied, failure.Error);
        Assert.AreEqual(path, failure.FilePath);
    }

    private static CredentialCacheStore Store(InMemoryKerberosFiles files) => new(files, _ => null, () => 1000);
}
