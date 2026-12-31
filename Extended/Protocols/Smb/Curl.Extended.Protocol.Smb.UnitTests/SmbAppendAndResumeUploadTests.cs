using System.Buffers.Binary;
using System.Text;
using Curl.Extended.Protocol.Smb.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// Pins that an <c>smb://</c> upload with <c>-a</c> or <c>-C</c> never replaces the remote file (BL-6990, EXT-236,
/// ADR-1694): the file is opened without truncation and every write lands at or after its end.
/// </summary>
[TestClass]
public sealed class SmbAppendAndResumeUploadTests
{
    private const byte OpenCommand = 0xa2;
    private const byte WriteCommand = 0x2f;
    private const byte CloseCommand = 0x04;
    private const byte TreeDisconnectCommand = 0x71;
    private const uint OverwriteIf = 5;
    private const uint OpenIf = 3;
    private const uint ShareRead = 1;
    private const uint ShareAll = 7;
    private const int EndOfFileOffset = 92;

    [TestMethod]
    public async Task TransferAsync_UploadWithoutAppend_OverwritesAsBefore()
    {
        (TransferResult result, List<byte[]> sent) = await RunAsync(remoteSize: 0, "new", writeCount: 3);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        AssertOpened(sent, OverwriteIf, ShareAll);
        AssertWrite(sent, 0, "new");
    }

    [TestMethod]
    public async Task TransferAsync_AppendToAnExistingFile_WritesAtItsEndWithoutTruncatingAndDeniesOtherWriters()
    {
        (TransferResult result, List<byte[]> sent) = await RunAsync(remoteSize: 12, "new", writeCount: 3, append: true);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(3L, result.Report!.UploadSize);
        AssertOpened(sent, OpenIf, ShareRead);
        AssertWrite(sent, 12, "new");
    }

    [TestMethod]
    public async Task TransferAsync_AppendToAMissingFile_CreatesItAndWritesFromTheStart()
    {
        (TransferResult result, List<byte[]> sent) = await RunAsync(remoteSize: 0, "new", writeCount: 3, append: true);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        AssertOpened(sent, OpenIf, ShareRead);
        AssertWrite(sent, 0, "new");
    }

    [TestMethod]
    public async Task TransferAsync_AppendAnEmptyUpload_SendsNoWriteAndClosesTheFile()
    {
        (TransferResult result, List<byte[]> sent) = await RunAsync(remoteSize: 12, string.Empty, writeCount: null, append: true);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
        Assert.IsFalse(sent.Exists(frame => frame[8] == WriteCommand));
        Assert.IsTrue(sent.Exists(frame => frame[8] == CloseCommand), "no CLOSE request was sent");
        Assert.IsTrue(sent.Exists(frame => frame[8] == TreeDisconnectCommand), "no TREE_DISCONNECT request was sent");
    }

    [TestMethod]
    public async Task TransferAsync_ResumeFromAnOffset_SkipsThatMuchOfTheSourceAndAppends()
    {
        (TransferResult result, List<byte[]> sent) = await RunAsync(remoteSize: 12, "abcdef", writeCount: 4, resumeFrom: 2);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(4L, result.Report!.UploadSize);
        AssertOpened(sent, OpenIf, ShareRead);
        AssertWrite(sent, 12, "cdef");
    }

    [TestMethod]
    public async Task TransferAsync_AppendWithResumeFrom_SkipsThatMuchOfTheSourceAndAppends()
    {
        (TransferResult result, List<byte[]> sent) = await RunAsync(remoteSize: 12, "abcdef", writeCount: 4, append: true, resumeFrom: 2);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        AssertWrite(sent, 12, "cdef");
    }

    [TestMethod]
    public async Task TransferAsync_ResumeFromUnknownOffset_SkipsTheRemoteSizeAndAppendsTheRest()
    {
        (TransferResult result, List<byte[]> sent) = await RunAsync(remoteSize: 4, "abcdef", writeCount: 2, unknownOffset: true);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        AssertOpened(sent, OpenIf, ShareRead);
        AssertWrite(sent, 4, "ef");
    }

    [TestMethod]
    public async Task TransferAsync_ResumeOffsetPastTheSource_SendsNoWrite()
    {
        (TransferResult result, List<byte[]> sent) = await RunAsync(remoteSize: 12, "abcdef", writeCount: null, resumeFrom: 99);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
        AssertOpened(sent, OpenIf, ShareRead);
        Assert.IsFalse(sent.Exists(frame => frame[8] == WriteCommand));
    }

    [TestMethod]
    public async Task TransferAsync_AppendToAFileOfNegativeSize_Exits8AndWritesNothing()
    {
        (TransferResult result, List<byte[]> sent) = await RunAsync(remoteSize: -1, "new", writeCount: null, append: true);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.IsFalse(sent.Exists(frame => frame[8] == WriteCommand));
    }

    private static void AssertOpened(List<byte[]> sent, uint disposition, uint shareAccess)
    {
        byte[] open = sent.Single(frame => frame[8] == OpenCommand);
        Assert.AreEqual(disposition, BinaryPrimitives.ReadUInt32LittleEndian(open.AsSpan(SmbMessageHeader.Length + 36)));
        Assert.AreEqual(shareAccess, BinaryPrimitives.ReadUInt32LittleEndian(open.AsSpan(SmbMessageHeader.Length + 32)));
    }

    private static void AssertWrite(List<byte[]> sent, long offset, string data)
    {
        byte[] write = sent.Single(frame => frame[8] == WriteCommand);
        Assert.AreEqual((uint)offset, BinaryPrimitives.ReadUInt32LittleEndian(write.AsSpan(SmbMessageHeader.Length + 7)));
        Assert.AreEqual(data, Encoding.ASCII.GetString(write.AsSpan(SmbMessageHeader.Length + 32)));
    }

    // A null writeCount scripts no write response: the upload must send no write.
    private static async Task<(TransferResult Result, List<byte[]> Sent)> RunAsync(
        long remoteSize, string source, ushort? writeCount, bool append = false, long? resumeFrom = null, bool unknownOffset = false)
    {
        byte[] opened = SmbRecordedExchange.UploadOpenCreated;
        BinaryPrimitives.WriteInt64LittleEndian(opened.AsSpan(EndOfFileOffset), remoteSize);
        byte[][] writes = writeCount is { } count ? [SmbRecordedExchange.WriteAccepted(count)] : [];
        var connection = new ScriptedConnection(
            [SmbRecordedExchange.TreeConnectAccepted, opened, .. writes, SmbRecordedExchange.CloseAccepted, SmbRecordedExchange.TreeDisconnectAccepted]);
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(SmbRecordedExchange.UploadUrl),
            Output = new MemoryStream(),
            Upload = new MemoryStream(Encoding.ASCII.GetBytes(source)),
            Append = append,
            ResumeFrom = resumeFrom,
            ResumeUploadFromUnknownOffset = unknownOffset,
        };
        SmbUrlPath.TryParse("/share/dir/x.txt", out SmbUrlPath? path);
        var transfer = new SmbFileTransfer(connection, new SmbMessageReader(connection), 0x0800, context);

        TransferResult result = await transfer.TransferAsync(SmbRecordedExchange.Host, path!);

        return (result, Frames(connection.Sent));
    }

    private static List<byte[]> Frames(byte[] sent)
    {
        List<byte[]> frames = [];
        for (int start = 0; start < sent.Length;)
        {
            int length = SmbMessageHeader.NetBiosHeaderLength + BinaryPrimitives.ReadUInt16BigEndian(sent.AsSpan(start + 2));
            frames.Add(sent[start..(start + length)]);
            start += length;
        }

        return frames;
    }
}
