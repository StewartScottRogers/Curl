using System.Buffers.Binary;
using System.Net;
using System.Text;
using Curl.Extended.Protocol.Smb.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// Pins that an <c>smb://</c> download honours <c>-C</c> and <c>-r</c> (BL-6381, EXT-141): it reads from the
/// offset with READ_ANDX, writes only those bytes, and reports only them as <c>%{size_download}</c>. The file
/// the open response describes is <see cref="SmbRecordedExchange.FileContent" />, 11 bytes.
/// </summary>
[TestClass]
public sealed class SmbResumeAndRangeTests
{
    private static readonly NetworkCredential User = new("User", "Password");

    [TestMethod]
    public async Task ExecuteAsync_ResumeFromInsideTheFile_ReadsFromTheOffsetAndReportsOnlyThoseBytes()
    {
        (TransferResult result, string written, ScriptedConnection connection) = await RunAsync(resumeFrom: 6, range: null, "world");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("world", written);
        Assert.AreEqual(5L, result.BytesTransferred);
        Assert.AreEqual(5L, result.Report!.DownloadSize);
        AssertReadAt(6, connection);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeFromTheFilesSize_SucceedsWithNothingReadOrWritten()
    {
        (TransferResult result, string written, ScriptedConnection connection) = await RunAsync(resumeFrom: 11, range: null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(string.Empty, written);
        Assert.AreEqual(0L, result.Report!.DownloadSize);
        Assert.IsFalse(ContainsReadRequest(connection));
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeFromPastTheFilesSize_Exits36AndWritesNothing()
    {
        (TransferResult result, string written, ScriptedConnection connection) = await RunAsync(resumeFrom: 12, range: null);

        Assert.AreEqual(CurlExitCode.BadDownloadResume, result.ExitCode);
        Assert.AreEqual("Couldn't resume download", result.ErrorMessage);
        Assert.AreEqual(string.Empty, written);
        Assert.IsFalse(ContainsReadRequest(connection));
        AssertClosedAndDisconnected(connection);
    }

    [TestMethod]
    public async Task ExecuteAsync_BoundedRange_WritesOnlyTheRangeEvenWhenTheServerSendsTheRestOfTheFile()
    {
        (TransferResult result, string written, ScriptedConnection connection) = await RunAsync(resumeFrom: null, ByteRange.Bounded(2, 4), "llo world");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("llo", written);
        Assert.AreEqual(3L, result.Report!.DownloadSize);
        AssertReadAt(2, connection);
    }

    [TestMethod]
    public async Task ExecuteAsync_BoundedRangeEndingPastTheEnd_StopsAtTheEndOfTheFile()
    {
        (TransferResult result, string written, _) = await RunAsync(resumeFrom: null, ByteRange.Bounded(6, 100), "world");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("world", written);
    }

    [TestMethod]
    public async Task ExecuteAsync_RangeFromAnOffset_ReadsToTheEnd()
    {
        (TransferResult result, string written, ScriptedConnection connection) = await RunAsync(resumeFrom: null, ByteRange.FromOffset(6), "world");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("world", written);
        AssertReadAt(6, connection);
    }

    [TestMethod]
    [DataRow(5L, 6L, "world")]
    [DataRow(100L, 0L, "hello world")]
    public async Task ExecuteAsync_SuffixRange_ReadsTheLastBytesOrTheWholeShorterFile(long length, long expectedOffset, string content)
    {
        (TransferResult result, string written, ScriptedConnection connection) = await RunAsync(resumeFrom: null, ByteRange.Suffix(length), content);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(content, written);
        AssertReadAt(expectedOffset, connection);
    }

    [TestMethod]
    [DataRow(11L)]
    [DataRow(20L)]
    public async Task ExecuteAsync_RangeStartingAtOrPastTheEnd_Exits33ReadsNothingAndClosesTheFile(long firstByte)
    {
        (TransferResult result, string written, ScriptedConnection connection) = await RunAsync(resumeFrom: null, ByteRange.Bounded(firstByte, 30));

        Assert.AreEqual(CurlExitCode.RangeError, result.ExitCode);
        Assert.AreEqual("Requested range was not delivered by the server", result.ErrorMessage);
        Assert.AreEqual(string.Empty, written);
        Assert.IsFalse(ContainsReadRequest(connection));
        AssertClosedAndDisconnected(connection);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeFromZeroAndNoRange_ReadsTheWholeFile()
    {
        (TransferResult result, string written, ScriptedConnection connection) = await RunAsync(resumeFrom: 0, range: null, SmbRecordedExchange.FileContent);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(SmbRecordedExchange.FileContent, written);
        AssertReadAt(0, connection);
    }

    private static async Task<(TransferResult Result, string Written, ScriptedConnection Connection)> RunAsync(long? resumeFrom, ByteRange? range, string? readData = null)
    {
        var replies = new List<byte[]>
        {
            SmbRecordedExchange.NegotiateResponse,
            SmbRecordedExchange.SessionSetupAccepted,
            SmbRecordedExchange.TreeConnectAccepted,
            SmbRecordedExchange.OpenAccepted,
        };
        if (readData is not null)
        {
            replies.Add(ReadResponse(Encoding.ASCII.GetBytes(readData)));
        }

        replies.Add(SmbRecordedExchange.CloseAccepted);
        replies.Add(SmbRecordedExchange.TreeDisconnectAccepted);
        var connection = new ScriptedConnection([.. replies]);
        var output = new MemoryStream();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(SmbRecordedExchange.DownloadUrl),
            Output = output,
            Credentials = User,
            ResumeFrom = resumeFrom,
            Range = range,
        };

        TransferResult result = await new SmbProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), SmbCurlOperatingSystem.Linux).ExecuteAsync(context);
        return (result, Encoding.ASCII.GetString(output.ToArray()), connection);
    }

    // The measured read request names offset 0; the one a resume or range sends differs only in the offset field.
    private static byte[] ReadRequestAt(long offset)
    {
        byte[] request = [.. SmbRecordedExchange.ReadRequest];
        BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(SmbMessageHeader.Length + 7), (uint)offset);
        return request;
    }

    private static void AssertClosedAndDisconnected(ScriptedConnection connection)
    {
        Assert.IsTrue(Contains(connection.Sent, SmbRecordedExchange.CloseRequest), "no CLOSE request was sent");
        Assert.IsTrue(Contains(connection.Sent, SmbRecordedExchange.TreeDisconnectRequest), "no TREE_DISCONNECT request was sent");
    }

    private static void AssertReadAt(long offset, ScriptedConnection connection) =>
        Assert.IsTrue(Contains(connection.Sent, ReadRequestAt(offset)), $"no read request at offset {offset} was sent");

    private static bool ContainsReadRequest(ScriptedConnection connection) =>
        Enumerable.Range(0, 64).Any(offset => Contains(connection.Sent, ReadRequestAt(offset)));

    private static bool Contains(byte[] haystack, byte[] needle) => haystack.AsSpan().IndexOf(needle) >= 0;

    private static byte[] ReadResponse(byte[] data)
    {
        const int DataStart = SmbMessageHeader.Length + 27;
        byte[] reply = new byte[DataStart + data.Length];
        SmbRecordedExchange.ReadAccepted.AsSpan(0, DataStart).CopyTo(reply);
        BinaryPrimitives.WriteUInt16BigEndian(reply.AsSpan(2), (ushort)(reply.Length - SmbMessageHeader.NetBiosHeaderLength));
        BinaryPrimitives.WriteUInt16LittleEndian(reply.AsSpan(SmbMessageHeader.Length + 11), (ushort)data.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(reply.AsSpan(SmbMessageHeader.Length + 25), (ushort)data.Length);
        data.CopyTo(reply.AsSpan(DataStart));
        return reply;
    }
}
