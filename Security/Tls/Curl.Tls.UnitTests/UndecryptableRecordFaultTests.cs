namespace Curl.Tls;

/// <summary>
/// What the hand-built client names as wrong with a record that does not decrypt, by cipher suite, as curl 8.24.0 on
/// OpenSSL 3.5.10 named it for a record of zeros, a last byte changed, a byte too many and one of 8 bytes (BL-7360, ADR-1982).
/// </summary>
[TestClass]
public sealed class UndecryptableRecordFaultTests
{
    [TestMethod]
    [DataRow(Tls12BulkCipher.Aes128Gcm, Tls12MacAlgorithm.None, false, TlsReadFault.CipherOperationFailed)]
    [DataRow(Tls12BulkCipher.Aes256Gcm, Tls12MacAlgorithm.None, false, TlsReadFault.CipherOperationFailed)]
    [DataRow(Tls12BulkCipher.Aria128Gcm, Tls12MacAlgorithm.None, false, TlsReadFault.CipherOperationFailed)]
    [DataRow(Tls12BulkCipher.Aes128Ccm, Tls12MacAlgorithm.None, false, TlsReadFault.CipherOperationFailed)]
    [DataRow(Tls12BulkCipher.Aes128Ccm8, Tls12MacAlgorithm.None, false, TlsReadFault.CipherOperationFailed)]
    [DataRow(Tls12BulkCipher.ChaCha20Poly1305, Tls12MacAlgorithm.None, false, null)]
    [DataRow(Tls12BulkCipher.Aes128Cbc, Tls12MacAlgorithm.HmacSha1, false, TlsReadFault.CipherOperationFailed)]
    [DataRow(Tls12BulkCipher.Aes256Cbc, Tls12MacAlgorithm.HmacSha256, false, TlsReadFault.CipherOperationFailed)]
    [DataRow(Tls12BulkCipher.Aes256Cbc, Tls12MacAlgorithm.HmacSha384, false, null)]
    [DataRow(Tls12BulkCipher.Camellia128Cbc, Tls12MacAlgorithm.HmacSha256, false, null)]
    [DataRow(Tls12BulkCipher.Aes128Cbc, Tls12MacAlgorithm.HmacSha1, true, null)]
    [DataRow(Tls12BulkCipher.Aes256Cbc, Tls12MacAlgorithm.HmacSha384, true, null)]
    [DataRow(Tls12BulkCipher.Null, Tls12MacAlgorithm.HmacSha1, false, null)]
    public void Unprotect_Tls12RecordWithItsLastByteChanged_IsBadRecordMacWithTheSuitesFault(
        Tls12BulkCipher bulkCipher, Tls12MacAlgorithm macAlgorithm, bool encryptThenMac, TlsReadFault? fault)
    {
        Tls12RecordProtectionParameters parameters = Tls12Parameters(bulkCipher, macAlgorithm, encryptThenMac);
        Tls12WriteKeys keys = Tls12Records.RandomKeys(parameters);
        using Tls12RecordWriteState writer = Tls12RecordWriteState.Create(parameters, keys, SystemTlsRandomSource.Instance);
        using Tls12RecordReadState reader = Tls12RecordReadState.Create(parameters, keys);
        byte[] fragment = Tls12Records.Split(writer.Protect(TlsContentType.ApplicationData, new byte[40]))[0].Fragment;
        fragment[^1] ^= 1;

        TlsDecodeResult<byte[]> result = reader.Unprotect(TlsContentType.ApplicationData, fragment);

        Assert.AreEqual(TlsAlertDescription.BadRecordMac, result.Alert);
        Assert.AreEqual(fault, result.ReadFault);
    }

    [TestMethod]
    [DataRow(Tls12BulkCipher.Aes128Gcm, Tls12MacAlgorithm.None, false, TlsAlertDescription.BadRecordMac, null)]
    [DataRow(Tls12BulkCipher.Aes128Ccm8, Tls12MacAlgorithm.None, false, TlsAlertDescription.BadRecordMac, null)]
    [DataRow(Tls12BulkCipher.ChaCha20Poly1305, Tls12MacAlgorithm.None, false, TlsAlertDescription.BadRecordMac, null)]
    [DataRow(Tls12BulkCipher.Aes128Cbc, Tls12MacAlgorithm.HmacSha256, false, TlsAlertDescription.BadRecordMac, null)]
    [DataRow(Tls12BulkCipher.Aes128Cbc, Tls12MacAlgorithm.HmacSha256, true, TlsAlertDescription.DecodeError, TlsReadFault.LengthTooShort)]
    [DataRow(Tls12BulkCipher.Null, Tls12MacAlgorithm.HmacSha1, false, TlsAlertDescription.DecodeError, TlsReadFault.LengthTooShort)]
    public void Unprotect_Tls12RecordOfEightBytes_NamesTheLengthOnlyWhereTheMacComesFirst(
        Tls12BulkCipher bulkCipher, Tls12MacAlgorithm macAlgorithm, bool encryptThenMac, TlsAlertDescription alert, TlsReadFault? fault)
    {
        Tls12RecordProtectionParameters parameters = Tls12Parameters(bulkCipher, macAlgorithm, encryptThenMac);
        using Tls12RecordReadState reader = Tls12RecordReadState.Create(parameters, Tls12Records.RandomKeys(parameters));

        TlsDecodeResult<byte[]> result = reader.Unprotect(TlsContentType.ApplicationData, new byte[8]);

        Assert.AreEqual(alert, result.Alert);
        Assert.AreEqual(fault, result.ReadFault);
    }

    [TestMethod]
    [DataRow(0x1301, 40, null)]
    [DataRow(0x1302, 40, null)]
    [DataRow(0x1303, 40, null)]
    [DataRow(0x1304, 40, TlsReadFault.CipherOperationFailed)]
    [DataRow(0x1305, 40, TlsReadFault.CipherOperationFailed)]
    [DataRow(0x1304, 8, null)]
    public void Unprotect_Tls13RecordOfZeros_IsBadRecordMacWithTheSuitesFault(int cipherSuite, int length, TlsReadFault? fault)
    {
        Tls13CipherSuite suite = Tls13CipherSuite.Find((ushort)cipherSuite)!;
        using Tls13RecordProtection reader = Tls13RecordProtection.Create(suite, new byte[suite.KeySchedule.HashLength]);

        TlsDecodeResult<Tls13RecordContent> result = reader.Unprotect(RecordOfZeros(TlsContentType.ApplicationData, length));

        Assert.AreEqual(TlsAlertDescription.BadRecordMac, result.Alert);
        Assert.AreEqual(fault, result.ReadFault);
    }

    [TestMethod]
    public async Task ConnectAsync_Tls12FinishedThatDoesNotDecrypt_FailsNamingTheFault()
    {
        (Task<Tls12ConnectResult> pending, Tls12RecordTestServer server, _) = Tls12PipeDriver.Start(settings: OfferingAes128Gcm);
        await server.SendFlightAsync(await server.AnswerClientHelloAsync());

        await server.SendRawAsync([(byte)TlsContentType.ChangeCipherSpec, 3, 3, 0, 1, 1, .. RecordOfZeros(TlsContentType.Handshake, 40)]);

        TlsHandshakeFailure failure = (await pending).Failure!;
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertSent, failure.Origin);
        Assert.AreEqual(TlsAlertDescription.BadRecordMac, failure.Alert);
        Assert.AreEqual(TlsReadFault.CipherOperationFailed, failure.ReadFault);
    }

    [TestMethod]
    public async Task ConnectAsync_Tls13FlightThatDoesNotDecrypt_FailsNamingTheFault()
    {
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Tls13PipeDriver.Start(ChoosingAes128Ccm(), OfferingAes128Ccm);
        await server.SendServerHelloAsync();

        await server.SendRawAsync(RecordOfZeros(TlsContentType.ApplicationData, 40));

        TlsHandshakeFailure failure = (await pending).Failure!;
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertSent, failure.Origin);
        Assert.AreEqual(TlsAlertDescription.BadRecordMac, failure.Alert);
        Assert.AreEqual(TlsReadFault.CipherOperationFailed, failure.ReadFault);
    }

    [TestMethod]
    public async Task ReadAsync_Tls12RecordThatDoesNotDecrypt_FailsThisReadAndTheNextNamingTheFault()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await Tls12PipeDriver.ConnectAsync(settings: OfferingAes128Gcm);
        await using Tls12ClientStream stream = client;

        await server.SendRawAsync(RecordOfZeros(TlsContentType.ApplicationData, 40));

        await AssertTwoReadsFailAsync(stream);
    }

    [TestMethod]
    public async Task ReadAsync_Tls13RecordThatDoesNotDecrypt_FailsThisReadAndTheNextNamingTheFault()
    {
        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await Tls13PipeDriver.ConnectAsync(ChoosingAes128Ccm(), OfferingAes128Ccm);
        await using Tls13ClientStream stream = client;

        await server.SendRawAsync(RecordOfZeros(TlsContentType.ApplicationData, 40));

        await AssertTwoReadsFailAsync(stream);
    }

    private static Tls12ClientSettings OfferingAes128Gcm => Tls12PipeDriver.DefaultSettings with { CipherSuites = [0xC02B] };

    private static Tls13ClientSettings OfferingAes128Ccm => Tls13PipeDriver.DefaultSettings with { CipherSuites = [0x1304] };

    private static Tls13TestServer ChoosingAes128Ccm() => new(TestServerCredential.Ed25519()) { CipherSuite = 0x1304 };

    private static Tls12RecordProtectionParameters Tls12Parameters(Tls12BulkCipher bulkCipher, Tls12MacAlgorithm macAlgorithm, bool encryptThenMac) =>
        new(TlsProtocolVersion.Tls12, bulkCipher, macAlgorithm) { EncryptThenMac = encryptThenMac };

    private static byte[] RecordOfZeros(TlsContentType type, int length) => [(byte)type, 3, 3, 0, (byte)length, .. new byte[length]];

    private static async Task AssertTwoReadsFailAsync(Stream stream)
    {
        for (int read = 0; read < 2; read++)
        {
            TlsAlertException failure = await Assert.ThrowsExactlyAsync<TlsAlertException>(async () => await stream.ReadExactlyAsync(new byte[8]));
            Assert.AreEqual(TlsAlertDescription.BadRecordMac, failure.Alert);
            Assert.AreEqual(TlsReadFault.CipherOperationFailed, failure.ReadFault);
        }
    }
}
