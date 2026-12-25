using System.Buffers.Binary;
using System.Text;
using Curl.Testing;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// Pins <see cref="SmbSessionSetupRequest" /> to curl 8.21.0's 1024-byte limit, and its Unicode layout for a user or
/// domain outside ASCII (BL-7113, ADR-1768); its ASCII bytes are pinned through the handler.
/// </summary>
[TestClass]
public sealed class SmbSessionSetupRequestTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(948, 1024)]
    [DataRow(949, 0)]
    public void Encode_FitsUpTo1024Bytes(int userLength, int expectedByteCount)
    {
        var identity = new SmbIdentity(new string('u', userLength), "d");
        var negotiate = new SmbNegotiateResponse(new byte[SmbNegotiateResponse.ChallengeLength], 0);

        Diagnostics.Arrange("user length", userLength);
        byte[]? message = SmbSessionSetupRequest.Encode("pw", identity, SmbCurlOperatingSystem.Linux, negotiate);

        Diagnostics.Act("message", message is null ? "null (too large)" : $"{message.Length} bytes: {SmbDiagnostics.Messages(message)}");
        Diagnostics.Assert("byte count", expectedByteCount, message is null ? 0 : message[63] | (message[64] << 8));
        Assert.AreEqual(expectedByteCount, message is null ? 0 : message[63] | (message[64] << 8));
    }

    // Parameter offsets from the start of the message, and where the data bytes start.
    private const int Flags2Offset = 14;
    private const int CapabilitiesOffset = SmbMessageHeader.Length + 23;
    private const int ByteCountOffset = SmbMessageHeader.Length + 27;
    private const int BytesOffset = SmbMessageHeader.Length + 29;

    [TestMethod]
    [DataRow("J\u00fcrgen", "d")]
    [DataRow("u", "B\u00fcro")]
    public void Encode_UserOrDomainOutsideAsciiForAUnicodeServer_SendsEveryStringAsUtf16(string user, string domain)
    {
        var negotiate = new SmbNegotiateResponse(new byte[SmbNegotiateResponse.ChallengeLength], 0) { TakesUnicode = true };

        byte[] message = SmbSessionSetupRequest.Encode("pw", new SmbIdentity(user, domain), "os", negotiate)!;

        // One pad byte puts the first string on an even offset from the SMB header, after the two 24-byte responses.
        byte[] strings = [0, .. Encoding.Unicode.GetBytes(user + "\0" + domain + "\0os\0curl\0")];
        Assert.AreEqual(0x8041, BinaryPrimitives.ReadUInt16LittleEndian(message.AsSpan(Flags2Offset)));
        Assert.AreEqual(0x0cu, BinaryPrimitives.ReadUInt32LittleEndian(message.AsSpan(CapabilitiesOffset)));
        Assert.AreEqual(48 + strings.Length, BinaryPrimitives.ReadUInt16LittleEndian(message.AsSpan(ByteCountOffset)));
        CollectionAssert.AreEqual(strings, message[(BytesOffset + 48)..]);
        Assert.AreEqual(message.Length - SmbMessageHeader.NetBiosHeaderLength, BinaryPrimitives.ReadUInt16BigEndian(message.AsSpan(2)));
    }

    [TestMethod]
    public void Encode_AsciiCredentialsForAUnicodeServer_SendsTheSameBytesAsForAnyServer()
    {
        var identity = new SmbIdentity("User", "host");
        var negotiate = new SmbNegotiateResponse(new byte[SmbNegotiateResponse.ChallengeLength], 0);

        byte[]? message = SmbSessionSetupRequest.Encode("pw", identity, "os", negotiate with { TakesUnicode = true });

        CollectionAssert.AreEqual(SmbSessionSetupRequest.Encode("pw", identity, "os", negotiate), message);
    }

    [TestMethod]
    public void Encode_UserOutsideAsciiForAServerWithoutUnicode_SendsTheBytes()
    {
        var negotiate = new SmbNegotiateResponse(new byte[SmbNegotiateResponse.ChallengeLength], 0);

        byte[] message = SmbSessionSetupRequest.Encode("pw", new SmbIdentity("J\u00fcrgen", "d"), "os", negotiate)!;

        Assert.AreEqual(0x0041, BinaryPrimitives.ReadUInt16LittleEndian(message.AsSpan(Flags2Offset)));
        CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("J\u00fcrgen\0d\0os\0curl\0"), message[(BytesOffset + 48)..]);
    }
}
