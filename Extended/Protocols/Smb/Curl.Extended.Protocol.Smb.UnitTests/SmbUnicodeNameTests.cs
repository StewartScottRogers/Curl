using System.Buffers.Binary;
using System.Net;
using System.Text;
using Curl.Extended.Protocol.Smb.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// Pins BL-7034 (ADR-1745): a share or file name outside ASCII goes to a server offering
/// <c>CAP_UNICODE</c> as UTF-16LE in a message flagged <c>SMB_FLAGS2_UNICODE</c>, laid out
/// as MS-CIFS lays it out; every other name goes as the bytes curl sends.
/// </summary>
[TestClass]
public sealed class SmbUnicodeNameTests
{
    private const int Flags2Offset = 14;

    // Where the SESSION_SETUP_ANDX parameters put the capabilities.
    private const int SetupCapabilitiesOffset = SmbMessageHeader.Length + 23;

    // Where the NT_CREATE_ANDX parameters put the name length, and where its bytes start.
    private const int NameLengthOffset = SmbMessageHeader.Length + 6;
    private const int OpenBytesOffset = SmbMessageHeader.Length + 51;

    private const int TreeConnectBytesOffset = SmbMessageHeader.Length + 11;

    [TestMethod]
    [DataRow("x.txt", false)]
    [DataRow("h\u00f6he \u00fc.txt", true)]
    public void IsNeeded_TrueOnlyForUtf8OutsideAscii(string name, bool expected) =>
        Assert.AreEqual(expected, SmbUnicodeName.IsNeeded(Encoding.UTF8.GetBytes(name)));

    [TestMethod]
    public void IsNeeded_BytesThatAreNotUtf8_AreSentAsTheyAre() =>
        Assert.IsFalse(SmbUnicodeName.IsNeeded([0xff, 0xfe]));

    [TestMethod]
    [DataRow("/share/x.txt", false)]
    [DataRow("/%C3%BC/x.txt", true)]
    [DataRow("/share/%C3%BC.txt", true)]
    public void HasUnicodeNames_TrueForAShareOrFileOutsideAscii(string absolutePath, bool expected)
    {
        SmbUrlPath.TryParse(absolutePath, out SmbUrlPath? path);

        Assert.AreEqual(expected, path!.HasUnicodeNames);
    }

    [TestMethod]
    public void Encode_OpenOfANameOutsideAscii_PadsThenSendsUtf16()
    {
        byte[] request = SmbOpenRequest.Encode(Encoding.UTF8.GetBytes("\u00f1ame.txt"), 1, 2, SmbOpenPurpose.Overwrite, serverTakesUnicode: true)!;

        Assert.AreEqual(0x8041, BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(Flags2Offset)));
        Assert.AreEqual(16, BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(NameLengthOffset)));
        CollectionAssert.AreEqual(
            (byte[])[0, .. Encoding.Unicode.GetBytes("\u00f1ame.txt\0")],
            request[OpenBytesOffset..]);
        Assert.AreEqual(19, BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(OpenBytesOffset - 2)));
    }

    [TestMethod]
    public void Encode_OpenForAServerWithoutUnicode_SendsTheBytes()
    {
        byte[] name = Encoding.UTF8.GetBytes("\u00f1ame.txt");

        byte[] request = SmbOpenRequest.Encode(name, 1, 2, SmbOpenPurpose.Read)!;

        Assert.AreEqual(0x0041, BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(Flags2Offset)));
        CollectionAssert.AreEqual((byte[])[.. name, 0], request[OpenBytesOffset..]);
    }

    [TestMethod]
    public void Encode_OpenPastTheByteLimitAsUtf16_IsRefused() =>
        Assert.IsNull(SmbOpenRequest.Encode(Encoding.UTF8.GetBytes("\u00f1" + new string('a', 511)), 1, 2, SmbOpenPurpose.Read, serverTakesUnicode: true));

    [TestMethod]
    public void Encode_TreeConnectToAShareOutsideAscii_SendsAUtf16PathAndAByteServiceName()
    {
        byte[] request = SmbTreeConnectRequest.Encode("host", Encoding.UTF8.GetBytes("\u00fc"), 1, serverTakesUnicode: true)!;

        Assert.AreEqual(0x8041, BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(Flags2Offset)));
        CollectionAssert.AreEqual(
            (byte[])[0, .. Encoding.Unicode.GetBytes("\\\\host\\\u00fc\0"), .. "?????\0"u8],
            request[TreeConnectBytesOffset..]);
    }

    [TestMethod]
    [DataRow("h%C3%B6he%20%C3%BC.txt", "h\u00f6he \u00fc.txt", false)]
    [DataRow("%C3%B1ame.txt", "\u00f1ame.txt", true)]
    public async Task ExecuteAsync_FileNameOutsideAscii_IsOpenedByItsUtf16Name(string urlName, string name, bool upload)
    {
        var connection = new ScriptedConnection(
            SmbRecordedExchange.NegotiateResponse,
            SmbRecordedExchange.SessionSetupAccepted,
            SmbRecordedExchange.TreeConnectAccepted,
            SmbRecordedExchange.OpenAccepted);
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("smb://127.0.0.1/share/" + urlName),
            Output = new MemoryStream(),
            Upload = upload ? new MemoryStream([1]) : null,
            Credentials = new NetworkCredential("User", "Password"),
        };

        await new SmbProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), SmbCurlOperatingSystem.Linux)
            .ExecuteAsync(context);

        SmbOpenPurpose purpose = upload ? SmbOpenPurpose.Overwrite : SmbOpenPurpose.Read;
        byte[] sent = connection.Sent;
        byte[] open = SmbOpenRequest.Encode(Encoding.UTF8.GetBytes(name), UserIdOf(), TreeIdOf(), purpose, serverTakesUnicode: true)!;
        Assert.IsGreaterThanOrEqualTo(0, sent.AsSpan().IndexOf(open));

        // The session setup, the second message, declares CAP_LARGE_FILES | CAP_UNICODE.
        int setup = SmbNegotiateRequest.Encode().Length;
        Assert.AreEqual(0x0cu, BinaryPrimitives.ReadUInt32LittleEndian(sent.AsSpan(setup + SetupCapabilitiesOffset)));
    }

    private static ushort UserIdOf() => SmbMessageHeader.ReadUserId(SmbRecordedExchange.SessionSetupAccepted);

    private static ushort TreeIdOf() => SmbMessageHeader.ReadTreeId(SmbRecordedExchange.TreeConnectAccepted);
}
