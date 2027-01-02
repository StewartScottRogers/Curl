using System.Buffers.Binary;
using System.Net;
using System.Text;
using Curl.Extended.Protocol.Smb.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// Pins what an <c>smb://</c> upload sends under <c>--crlf</c> and <c>-B</c> (BL-7720, ADR-2070), as measured on
/// 2027-01-02 with Ubuntu's curl 8.18.0 against <c>Record-CurlExchange.ps1 -Script</c>: the converted bytes, cut
/// to the source's own length. curl 8.24.0 has no SMB and refuses the URL with exit 1. <c>-B</c> converts off
/// Windows only.
/// </summary>
[TestClass]
public sealed class SmbUploadLineEndingTests
{
    private const byte WriteCommand = 0x2f;

    // The 7 bytes measured, and the 7 curl sends of the 9 they convert to.
    private const string Source = "a\nb\r\nc\n";
    private const string Converted = "a\r\nb\r\nc";

    [TestMethod]
    public async Task ExecuteAsync_UploadWithoutCrlfOrUseAscii_SendsTheSourceUnchanged()
    {
        (TransferResult result, List<(uint Offset, string Data)> writes) = await RunAsync(Source, [7]);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { (0u, Source) }, writes);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExecuteAsync_UploadWithCrlf_SendsConvertedBytesCutToTheSourceLength(bool convertsAsciiUploads)
    {
        (TransferResult result, List<(uint Offset, string Data)> writes) =
            await RunAsync(Source, [7], crlf: true, convertsAsciiUploads: convertsAsciiUploads);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(7L, result.Report!.UploadSize);
        CollectionAssert.AreEqual(new[] { (0u, Converted) }, writes);
    }

    [TestMethod]
    public async Task ExecuteAsync_UseAsciiUploadOffWindows_ConvertsAsCrlfDoes()
    {
        (_, List<(uint Offset, string Data)> writes) = await RunAsync(Source, [7], useAscii: true, convertsAsciiUploads: true);

        CollectionAssert.AreEqual(new[] { (0u, Converted) }, writes);
    }

    [TestMethod]
    public async Task ExecuteAsync_UseAsciiUploadOnWindows_SendsTheSourceUnchanged()
    {
        (_, List<(uint Offset, string Data)> writes) = await RunAsync(Source, [7], useAscii: true, convertsAsciiUploads: false);

        CollectionAssert.AreEqual(new[] { (0u, Source) }, writes);
    }

    [TestMethod]
    public void ConvertsAsciiUploads_Default_IsTrueOffWindowsOnly()
    {
        var handler = new SmbProtocolHandler(new RecordingConnector(ConnectResult.Connected(new ScriptedConnection())));

        Assert.AreEqual(!OperatingSystem.IsWindows(), handler.ConvertsAsciiUploads);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConvertedUploadOfTwoWrites_ContinuesTheConvertedStreamUpToTheSourceLength()
    {
        string source = string.Concat(Enumerable.Repeat("abcdefg\n", 5000));

        (TransferResult result, List<(uint Offset, string Data)> writes) = await RunAsync(source, [32767, 7233], crlf: true);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { 0u, 32767u }, writes.Select(write => write.Offset).ToArray());
        Assert.AreEqual(source.Replace("\n", "\r\n", StringComparison.Ordinal)[..40000], writes[0].Data + writes[1].Data);
    }

    // lib/smb.c reads its upload once, so bytes the server did not count are not read again.
    [TestMethod]
    public async Task ExecuteAsync_ConvertedUploadTheServerWritesShort_SendsTheNextConvertedBytes()
    {
        (TransferResult result, List<(uint Offset, string Data)> writes) = await RunAsync("a\nb\nc\nd\n", [4, 4], crlf: true);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { (0u, "a\r\nb\r\nc\r"), (4u, "\nd\r\n") }, writes);
    }

    private static async Task<(TransferResult Result, List<(uint Offset, string Data)> Writes)> RunAsync(
        string source, ushort[] writeCounts, bool crlf = false, bool useAscii = false, bool convertsAsciiUploads = false)
    {
        var connection = new ScriptedConnection(
        [
            SmbRecordedExchange.NegotiateResponse,
            SmbRecordedExchange.SessionSetupAccepted,
            SmbRecordedExchange.TreeConnectAccepted,
            SmbRecordedExchange.UploadOpenCreated,
            .. writeCounts.Select(SmbRecordedExchange.WriteAccepted),
            SmbRecordedExchange.CloseAccepted,
            SmbRecordedExchange.TreeDisconnectAccepted,
        ]);
        var handler = new SmbProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), SmbCurlOperatingSystem.Linux)
        {
            ConvertsAsciiUploads = convertsAsciiUploads,
        };
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(SmbRecordedExchange.UploadUrl),
            Output = new MemoryStream(),
            Upload = new MemoryStream(Encoding.ASCII.GetBytes(source)),
            Credentials = new NetworkCredential("User", "Password"),
            ConvertLineEndings = crlf,
            UseAscii = useAscii,
        };

        TransferResult result = await handler.ExecuteAsync(context);

        return (result, Writes(connection.Sent));
    }

    // Each WRITE_ANDX sent: the file offset it names and the data it carries.
    private static List<(uint Offset, string Data)> Writes(byte[] sent)
    {
        List<(uint Offset, string Data)> writes = [];
        for (int start = 0; start < sent.Length;)
        {
            int length = SmbMessageHeader.NetBiosHeaderLength + BinaryPrimitives.ReadUInt16BigEndian(sent.AsSpan(start + 2));
            ReadOnlySpan<byte> frame = sent.AsSpan(start, length);
            if (frame[8] == WriteCommand)
            {
                uint offset = BinaryPrimitives.ReadUInt32LittleEndian(frame[(SmbMessageHeader.Length + 7)..]);
                writes.Add((offset, Encoding.ASCII.GetString(frame[(SmbMessageHeader.Length + 32)..])));
            }

            start += length;
        }

        return writes;
    }
}
