using System.Security.Cryptography;

namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="StorageDownloadVerification"/>, <see cref="DeclaredContentDigest"/> and <see cref="Crc32Checksum"/> (EXT-180, BL-6585, ADR-1566).</summary>
[TestClass]
public sealed class StorageDownloadVerificationTests
{
    private static readonly byte[] CheckString = "123456789"u8.ToArray();

    [TestMethod]
    public void CurrentChecksum_OfTheCheckString_IsTheStandardCrc32()
    {
        Crc32Checksum checksum = new(Crc32Checksum.Iso3309Polynomial);
        checksum.Append(CheckString.AsSpan(0, 4));
        checksum.Append(CheckString.AsSpan(4));

        Assert.AreEqual("CBF43926", Convert.ToHexString(checksum.CurrentChecksum()));
    }

    [TestMethod]
    public void CurrentChecksum_OfTheCheckString_IsTheStandardCrc32C()
    {
        Crc32Checksum checksum = new(Crc32Checksum.CastagnoliPolynomial);
        checksum.Append(CheckString);

        Assert.AreEqual("E3069283", Convert.ToHexString(checksum.CurrentChecksum()));
    }

    [TestMethod]
    public void Start_AnAlgorithmNotChecked_GivesNull() =>
        Assert.IsNull(DeclaredContentDigest.Start("h", "sha512", []));

    [TestMethod]
    [DataRow("crc32")]
    [DataRow("crc32c")]
    [DataRow("md5")]
    [DataRow("sha1")]
    [DataRow("sha256")]
    public void Matches_ContentOtherThanTheDeclaredHashOfIt_IsFalse(string algorithm)
    {
        using DeclaredContentDigest digest = DeclaredContentDigest.Start("h", algorithm, [1, 2, 3, 4])!;
        digest.Append(CheckString);

        Assert.IsFalse(digest.Matches());
        Assert.AreEqual("h", digest.Source);
    }

    [TestMethod]
    public void DeclaredBy_NoHeaders_GivesNoCheck() =>
        Assert.IsEmpty(StorageDownloadVerification.DeclaredBy(_ => null, etagIsMd5: true));

    [TestMethod]
    public void DeclaredBy_EtagThatIsNotTheMd5Form_GivesNoCheck()
    {
        Assert.IsEmpty(StorageDownloadVerification.DeclaredBy(name => name == "ETag" ? "\"zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz\"" : null, etagIsMd5: true));
        Assert.IsEmpty(StorageDownloadVerification.DeclaredBy(name => name == "ETag" ? "\"d41d8cd98f00b204e9800998ecf8427e\"" : null, etagIsMd5: false));
    }

    [TestMethod]
    public async Task CopyAsync_NothingDeclared_PassesTheBytesThroughAndReportsThem()
    {
        MemoryStream output = new();
        List<long> reported = [];

        (long copied, string? contradicted) = await StorageDownloadVerification.CopyAsync(new MemoryStream(CheckString), output, [], reported.Add, CancellationToken.None);

        Assert.AreEqual(9, copied);
        Assert.IsNull(contradicted);
        CollectionAssert.AreEqual(CheckString, output.ToArray());
        CollectionAssert.AreEqual(new long[] { 9 }, reported);
    }

    [TestMethod]
    public async Task CopyAsync_EveryDeclaredHashMatches_WritesTheBytesAndLeavesNoTemporaryFile()
    {
        string spoolName = "curl-download-*.tmp";
        int before = Directory.GetFiles(Path.GetTempPath(), spoolName).Length;
        MemoryStream output = new();
        List<DeclaredContentDigest> declared = StorageDownloadVerification.DeclaredBy(name => name == "Content-MD5" ? Convert.ToBase64String(MD5.HashData(CheckString)) : null, etagIsMd5: false);

        (long copied, string? contradicted) = await StorageDownloadVerification.CopyAsync(new MemoryStream(CheckString), output, declared, _ => { }, CancellationToken.None);

        Assert.AreEqual(9, copied);
        Assert.IsNull(contradicted);
        CollectionAssert.AreEqual(CheckString, output.ToArray());
        Assert.AreEqual(before, Directory.GetFiles(Path.GetTempPath(), spoolName).Length);
    }

    [TestMethod]
    public async Task CopyAsync_ADeclaredHashIsContradicted_WritesNothingAndNamesTheHash()
    {
        MemoryStream output = new();
        List<DeclaredContentDigest> declared = StorageDownloadVerification.DeclaredBy(name => name == "Content-MD5" ? Convert.ToBase64String(MD5.HashData([1])) : null, etagIsMd5: false);

        (long copied, string? contradicted) = await StorageDownloadVerification.CopyAsync(new MemoryStream(CheckString), output, declared, _ => { }, CancellationToken.None);

        Assert.AreEqual(0, copied);
        Assert.AreEqual("Content-MD5", contradicted);
        Assert.AreEqual(0, output.Length);
    }
}
