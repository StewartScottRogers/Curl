using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions.Transfer;

/// <summary>Pins how an upload is held to the length it had when the transfer started (EXT-310, ADR-2004).</summary>
[TestClass]
public sealed class StartLengthUploadTests
{
    [TestMethod]
    public async Task ReadPieceAsync_ASourceOfItsLength_GivesPiecesAndThenNone()
    {
        StartLengthUpload upload = Reading(new MemoryStream("0123456789"u8.ToArray()));

        Assert.AreEqual(10, upload.Length);
        Assert.AreEqual("0123", await PieceOf(upload, 4));
        Assert.AreEqual("456789", await PieceOf(upload, 100));
        Assert.AreEqual(string.Empty, await PieceOf(upload, 4));
    }

    [TestMethod]
    [DataRow(4, 2, "client read function EOF fail, only 6/10 of needed bytes read")]
    [DataRow(6, 2, "client read function EOF fail, only 6/10 of needed bytes read")]
    [DataRow(100, 1, "client read function EOF fail, only 6/10 of needed bytes read")]
    public async Task ReadPieceAsync_ASourceThatEndsBeforeItsLength_FailsWithExit26(int size, int failingRead, string message)
    {
        StartLengthUpload upload = Reading(new ResizedStream("012345", lengthAtStart: 10));
        for (int read = 1; read < failingRead; read++)
        {
            await upload.ReadPieceAsync(size, CancellationToken.None);
        }

        UploadFailure failure = await Assert.ThrowsExactlyAsync<UploadFailure>(() => upload.ReadPieceAsync(size, CancellationToken.None).AsTask());

        Assert.AreEqual(CurlExitCode.ReadError, failure.ExitCode);
        Assert.AreEqual(message, failure.Message);
    }

    [TestMethod]
    public async Task ReadToEndAsync_ASourceThatGrew_GivesTheBytesItStartedWith()
    {
        StartLengthUpload upload = Reading(new ResizedStream("0123456789", lengthAtStart: 6));

        Assert.AreEqual("012345", Encoding.ASCII.GetString(await upload.ReadToEndAsync(CancellationToken.None)));
    }

    [TestMethod]
    public async Task ReadToEndAsync_ASourceReadFromItsMiddle_CountsFromThere()
    {
        MemoryStream source = new("0123456789"u8.ToArray()) { Position = 7 };
        StartLengthUpload upload = Reading(source);

        Assert.AreEqual(3, upload.Length);
        Assert.AreEqual("789", Encoding.ASCII.GetString(await upload.ReadToEndAsync(CancellationToken.None)));
    }

    [TestMethod]
    [DataRow(false, 3L)]
    [DataRow(true, 0L)]
    public async Task ReadToEndAsync_ASourceOfNoKnownLengthOrOfZero_IsReadToItsEnd(bool canSeek, long lengthAtStart)
    {
        StartLengthUpload upload = Reading(new ResizedStream("0123456789", lengthAtStart, canSeek));

        Assert.IsNull(upload.Length);
        Assert.AreEqual("0123456789", Encoding.ASCII.GetString(await upload.ReadToEndAsync(CancellationToken.None)));
    }

    private static StartLengthUpload Reading(Stream source) => new(source, (exitCode, message) => new UploadFailure(exitCode, message));

    private static async Task<string> PieceOf(StartLengthUpload upload, int size) =>
        Encoding.ASCII.GetString(await upload.ReadPieceAsync(size, CancellationToken.None));

    private sealed class UploadFailure(CurlExitCode exitCode, string message) : Exception(message)
    {
        public CurlExitCode ExitCode { get; } = exitCode;
    }

    // A file whose size changed after the transfer started: it states one length and holds another.
    private sealed class ResizedStream(string content, long lengthAtStart, bool canSeek = true) : MemoryStream(Encoding.ASCII.GetBytes(content))
    {
        public override bool CanSeek => canSeek;

        public override long Length => lengthAtStart;
    }
}
