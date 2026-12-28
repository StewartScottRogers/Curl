using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Original.Protocol.Ssh.Scp;
using Curl.Original.Protocol.Ssh.Sftp;
using Curl.Protocol.Abstractions;
using Curl.Ssh;
using Curl.Ssh.Fakes;

namespace Curl.Original.Protocol.Ssh;

/// <summary>
/// Pins <c>--crlf</c> on SCP uploads as curl 8.24.0 behaves (<c>lib/vssh/libssh2.c</c>, upstream
/// test 694): a non-empty upload fails with exit 25 and <c>SCP cannot do CRLF conversions on
/// upload</c> before any channel is opened, an empty one uploads (BL-6845).
/// </summary>
[TestClass]
public sealed class ScpCrlfUploadTests
{
    private static readonly byte[] Input = "line1\nline2\r\nline3\n"u8.ToArray();

    private static readonly byte[] FileLine = "C0644 19 crlf.txt\n"u8.ToArray();

    [TestMethod]
    public async Task UploadAsync_ConvertLineEndingsOnANonEmptyUpload_FailsWithExit25BeforeOpeningAChannel()
    {
        ScriptedConnection connection = new(ScpServerScript.Receiving().Bytes);

        SshTransferException failure = await Assert.ThrowsExactlyAsync<SshTransferException>(async () => await Upload(connection, Input, convertLineEndings: true));

        Assert.AreEqual(CurlExitCode.UploadFailed, failure.ExitCode);
        Assert.AreEqual("SCP cannot do CRLF conversions on upload", failure.Message);
        Assert.AreEqual(0, connection.Written.Length);
    }

    [TestMethod]
    public async Task UploadAsync_ConvertLineEndingsOnAnEmptyUpload_Uploads()
    {
        ScriptedConnection connection = new(ScpServerScript.Receiving().Bytes);

        TransferResult result = await Upload(connection, [], convertLineEndings: true);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0, result.BytesTransferred);
    }

    [TestMethod]
    public async Task UploadAsync_NoConversion_SendsTheUnchangedBytes()
    {
        ScriptedConnection connection = new(ScpServerScript.Receiving().Bytes);

        TransferResult result = await Upload(connection, Input, convertLineEndings: false);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(19, result.BytesTransferred);
        CollectionAssert.AreEqual(FileLine.Concat(Input).ToArray(), ScpServerScript.ChannelBytes(connection.Written));
    }

    private static async Task<TransferResult> Upload(ScriptedConnection connection, byte[] source, bool convertLineEndings) =>
        await new ScpFileUpload(SftpSessionTests.Transport(connection), NoTransferEvents.Instance) { ConvertLineEndings = convertLineEndings }
            .UploadAsync("/x/crlf.txt", TransferContext.DefaultCreateFileMode, new MemoryStream(source), NoTransferProgress.Instance, CancellationToken.None);
}
