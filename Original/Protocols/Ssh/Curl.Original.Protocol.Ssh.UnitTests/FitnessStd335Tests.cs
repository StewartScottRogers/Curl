using System.Security.Cryptography;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Ssh.Fakes;
using static Curl.Ssh.Fakes.SshTestEncoding;

namespace Curl.Original.Protocol.Ssh.Sftp;

/// <summary>
/// Pins STD-335 (BL-6489): <c>--crlf</c> reaches an SFTP upload, so every line feed not already
/// after a carriage return is stored as a carriage-return line-feed pair and the file is
/// 21 bytes, not the 19 given.
/// </summary>
[TestClass]
public sealed class FitnessStd335Tests
{
    private const UnixFileMode Mode0644 =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    private const uint NewFile = 0x1A;

    private static readonly byte[] Input = "line1\nline2\r\nline3\n"u8.ToArray();

    private static readonly byte[] Converted = "line1\r\nline2\r\nline3\r\n"u8.ToArray();

    [TestMethod]
    [DataRow(true, "4eddda61", 21, DisplayName = "--crlf: 21 bytes")]
    [DataRow(false, "ea843c84", 19, DisplayName = "no --crlf: 19 bytes")]
    public async Task UploadAsync_LineFeedsWithAndWithoutCrlf_StoresTheBytesAndSizeTheFindingExpects(bool crlf, string md5Prefix, int size)
    {
        byte[] expected = crlf ? Converted : Input;
        SftpServerScript script = SftpServerScript.Started().HomeDirectory().Handle().Status(2, SftpStatusCode.Ok).Status(3, SftpStatusCode.Ok);
        ScriptedConnection connection = new(script.Bytes);
        SftpUploadOptions options = new(0, false, false, false, Mode0644, crlf);

        TransferResult result = await new SftpFileUpload(SftpSessionTests.Transport(connection), NoTransferEvents.Instance)
            .UploadAsync("/x/crlf.txt", options, new MemoryStream(Input), new RecordingProgress(), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(size, result.BytesTransferred);
        Assert.AreEqual(size, result.Report!.UploadSize, "%{size_upload}");
        Assert.StartsWith(md5Prefix, Convert.ToHexStringLower(MD5.HashData(expected)));
        List<byte[]> requests = SftpServerScript.SftpRequests(connection.Written);
        CollectionAssert.AreEqual(SftpServerScript.OpenRequest("/x/crlf.txt", NewFile, 1), requests[2]);
        CollectionAssert.AreEqual(SftpServerScript.WriteRequest(2, 0, expected), requests[3]);
    }

    [TestMethod]
    public void From_CrlfAskedFor_CarriesItToTheUploadOptions()
    {
        Assert.IsTrue(SftpUploadOptions.From(new TransferContext { Url = CurlUrl.Parse("sftp://h/x"), Output = Stream.Null, ConvertLineEndings = true }).ConvertLineEndings);
        Assert.IsFalse(SftpUploadOptions.From(new TransferContext { Url = CurlUrl.Parse("sftp://h/x"), Output = Stream.Null }).ConvertLineEndings);
    }

    private sealed class RecordingProgress : ITransferProgress
    {
        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal)
        {
        }

        public void ReportUploaded(long bytesSoFar, long? expectedTotal)
        {
        }
    }
}
