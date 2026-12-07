using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Original.Protocol.Ssh.Scp;
using Curl.Original.Protocol.Ssh.Sftp;
using Curl.Protocol.Abstractions;
using Curl.Ssh.Fakes;

namespace Curl.Original.Protocol.Ssh;

/// <summary>
/// Pins <c>--crlf</c> on SCP uploads as curl 8.18.0 (libssh2 1.11.1) behaves, measured
/// 2026-12-07 against OpenSSH's sshd with a recording <c>scp -t</c>: the bytes sent are
/// converted (19 become 21), the <c>C</c> line still announces the unconverted size 19,
/// <c>%{size_upload}</c> is 21 and the exit code 0 (BL-6539).
/// </summary>
[TestClass]
public sealed class ScpCrlfUploadTests
{
    private static readonly byte[] Input = "line1\nline2\r\nline3\n"u8.ToArray();

    private static readonly byte[] FileLine = "C0644 19 crlf.txt\n"u8.ToArray();

    private static readonly byte[] Converted = "line1\r\nline2\r\nline3\r\n"u8.ToArray();

    [TestMethod]
    public async Task UploadAsync_ConvertLineEndings_SendsTheConvertedBytesUnderTheUnconvertedSizeAsMeasured()
    {
        (TransferResult result, byte[] channelBytes) = await UploadAsync(convertLineEndings: true);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(21, result.BytesTransferred);
        CollectionAssert.AreEqual(FileLine.Concat(Converted).ToArray(), channelBytes);
    }

    [TestMethod]
    public async Task UploadAsync_NoConversion_SendsTheUnchangedBytes()
    {
        (TransferResult result, byte[] channelBytes) = await UploadAsync(convertLineEndings: false);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(19, result.BytesTransferred);
        CollectionAssert.AreEqual(FileLine.Concat(Input).ToArray(), channelBytes);
    }

    private static async Task<(TransferResult Result, byte[] ChannelBytes)> UploadAsync(bool convertLineEndings)
    {
        ScriptedConnection connection = new(ScpServerScript.Receiving().Bytes);
        TransferResult result = await new ScpFileUpload(SftpSessionTests.Transport(connection), NoTransferEvents.Instance) { ConvertLineEndings = convertLineEndings }
            .UploadAsync("/x/crlf.txt", TransferContext.DefaultCreateFileMode, new MemoryStream(Input), NoTransferProgress.Instance, CancellationToken.None);
        return (result, ScpServerScript.ChannelBytes(connection.Written));
    }
}
