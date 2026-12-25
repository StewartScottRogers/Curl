using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Curl.Ntlm;

namespace Curl.Extended.Protocol.Smb;

/// <summary>
/// The SMB_COM_SESSION_SETUP_ANDX request curl 8.21.0 sends after the negotiate
/// (<c>smb_send_setup</c>): thirteen parameter words, then the 24-byte LM and NT
/// responses to the server's challenge (NTLMv1, <see cref="NtlmResponseComputation.ComputeV1" />,
/// not NTLMSSP), the user, the domain, curl's host triple and <c>curl</c>, each ended by a NUL;
/// all four as UTF-16LE for a user or domain outside ASCII sent to a Unicode server (ADR-1768).
/// </summary>
internal static class SmbSessionSetupRequest
{
    /// <summary>The most bytes curl's <c>struct smb_setup</c> holds after its parameter words.</summary>
    public const int MaxByteCount = 1024;

    // Word count through byte count: 1 + 4 (AndX) + 2 + 2 + 2 + 4 + 4 (lengths) + 4 + 4 + 2.
    private const int ParametersLength = 29;

    private const int ResponseLength = 24;

    // SMB_WC_SETUP_ANDX.
    private const byte WordCount = 0x0d;

    // MAX_MESSAGE_SIZE: MAX_PAYLOAD_SIZE (0x8000) plus 0x1000.
    private const ushort MaxBufferSize = 0x9000;

    // SMB_CAP_LARGE_FILES.
    private const uint LargeFilesCapability = 0x08;

    // CAP_UNICODE.
    private const uint UnicodeCapability = 0x04;

    private const string ClientName = "curl";

    /// <summary>
    /// Encodes the request, NetBIOS header first, or refuses it as curl does when its
    /// bytes would pass <see cref="MaxByteCount" />.
    /// </summary>
    /// <param name="password">The password the responses are computed from.</param>
    /// <param name="identity">The user and domain to send.</param>
    /// <param name="operatingSystem">curl's host triple, such as <c>x86_64-pc-linux-gnu</c>.</param>
    /// <param name="negotiate">The challenge and session key the negotiate response carried.</param>
    /// <param name="declaresUnicode">
    /// Whether to declare <c>CAP_UNICODE</c>, for a transfer whose names are sent as UTF-16LE
    /// (ADR-1745).
    /// </param>
    /// <returns>The bytes to send, or <see langword="null" /> when they would not fit.</returns>
    /// <remarks>
    /// The strings are bytes, as curl 8.21.0 sends them, unless the server takes Unicode and the
    /// user or domain is outside ASCII: then the message is flagged <c>SMB_FLAGS2_UNICODE</c>,
    /// declares <c>CAP_UNICODE</c> and sends every string as UTF-16LE (ADR-1768).
    /// </remarks>
    public static byte[]? Encode(string password, SmbIdentity identity, string operatingSystem, SmbNegotiateResponse negotiate, bool declaresUnicode = false)
    {
        byte[] user = Encoding.UTF8.GetBytes(identity.User);
        byte[] domain = Encoding.UTF8.GetBytes(identity.Domain);
        bool unicode = negotiate.TakesUnicode && (SmbUnicodeName.IsNeeded(user) || SmbUnicodeName.IsNeeded(domain));
        byte[] strings = EncodeStrings([user, domain, Encoding.ASCII.GetBytes(operatingSystem), Encoding.ASCII.GetBytes(ClientName)], unicode);
        int byteCount = (2 * ResponseLength) + strings.Length;
        if (byteCount > MaxByteCount)
        {
            return null;
        }

        var body = new byte[ParametersLength + byteCount];
        WriteParameters(body.AsSpan(0, ParametersLength), negotiate.SessionKey, byteCount, declaresUnicode || unicode ? LargeFilesCapability | UnicodeCapability : LargeFilesCapability);
        Span<byte> bytes = body.AsSpan(ParametersLength);
        WriteResponses(bytes, password, negotiate.Challenge);
        strings.CopyTo(bytes[(2 * ResponseLength)..]);
        return SmbMessageHeader.Frame(SmbMessageHeader.SessionSetupAndXCommand, 0, 0, body, unicode);
    }

    // Each string with its NUL; as UTF-16LE, after the byte that puts the first on an even
    // offset from the SMB header, the responses before it being of even length.
    private static byte[] EncodeStrings(byte[][] texts, bool unicode)
    {
        byte[] joined = [.. texts.SelectMany(text => (byte[])[.. text, 0])];
        return unicode ? [0, .. SmbUnicodeName.ToUtf16(joined)] : joined;
    }

    private static void WriteParameters(Span<byte> parameters, uint sessionKey, int byteCount, uint capabilities)
    {
        parameters[0] = WordCount;
        parameters[1] = SmbMessageHeader.NoAndXCommand;
        BinaryPrimitives.WriteUInt16LittleEndian(parameters[5..], MaxBufferSize);
        BinaryPrimitives.WriteUInt16LittleEndian(parameters[7..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(parameters[9..], 1);
        BinaryPrimitives.WriteUInt32LittleEndian(parameters[11..], sessionKey);
        BinaryPrimitives.WriteUInt16LittleEndian(parameters[15..], ResponseLength);
        BinaryPrimitives.WriteUInt16LittleEndian(parameters[17..], ResponseLength);
        BinaryPrimitives.WriteUInt32LittleEndian(parameters[23..], capabilities);
        BinaryPrimitives.WriteUInt16LittleEndian(parameters[27..], (ushort)byteCount);
    }

    private static void WriteResponses(Span<byte> bytes, string password, byte[] challenge)
    {
        NtlmResponses responses = NtlmResponseComputation.ComputeV1(password, challenge, default);
        responses.LmChallengeResponse.CopyTo(bytes);
        responses.NtChallengeResponse.CopyTo(bytes[ResponseLength..]);
        CryptographicOperations.ZeroMemory(responses.LmChallengeResponse);
        CryptographicOperations.ZeroMemory(responses.NtChallengeResponse);
        CryptographicOperations.ZeroMemory(responses.SessionBaseKey);
        CryptographicOperations.ZeroMemory(responses.KeyExchangeKey);
    }
}
