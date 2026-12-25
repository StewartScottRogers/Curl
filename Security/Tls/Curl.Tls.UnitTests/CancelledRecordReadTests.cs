using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// Cancels a read when only part of a TLS record has arrived, as the QUIC receive loop does over a tunnel whenever one of its
/// timers is due, and checks that the next read returns the whole record (BL-7336).
/// </summary>
[TestClass]
public sealed class CancelledRecordReadTests
{
    private static readonly byte[] First = "the first record"u8.ToArray();
    private static readonly byte[] Second = "the second record"u8.ToArray();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(0, DisplayName = "before the record")]
    [DataRow(3, DisplayName = "inside the header")]
    [DataRow(5, DisplayName = "between the header and the body")]
    [DataRow(9, DisplayName = "inside the body")]
    public async Task Tls13_ReadCancelledPartWayThroughARecord_IsFollowedByReadsOfEveryRecord(int bytesArrived)
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        PartlyArrivedTransport transport = new(clientEnd);
        Tls13RecordTestServer server = new(serverEnd, new Tls13TestServer(TestServerCredential.Ed25519()));
        Task serverHandshake = server.HandshakeAsync();
        Tls13ConnectResult result = await Tls13ClientConnection.ConnectAsync(
            transport, Tls13PipeDriver.DefaultSettings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None);
        await serverHandshake;
        await using Tls13ClientStream stream = result.Stream!;

        await server.SendAsync(TlsContentType.ApplicationData, First);
        await server.SendAsync(TlsContentType.ApplicationData, Second);

        await AssertNothingIsLostAsync(stream, transport, bytesArrived);
    }

    [TestMethod]
    [DataRow(0, DisplayName = "before the record")]
    [DataRow(3, DisplayName = "inside the header")]
    [DataRow(5, DisplayName = "between the header and the body")]
    [DataRow(9, DisplayName = "inside the body")]
    public async Task Tls12_ReadCancelledPartWayThroughARecord_IsFollowedByReadsOfEveryRecord(int bytesArrived)
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        PartlyArrivedTransport transport = new(clientEnd);
        Tls12RecordTestServer server = new(serverEnd, new Tls12TestServer(TestServerCredential.Ed25519()));
        Task<Tls12ConnectResult> connecting = Tls12ClientConnection.ConnectAsync(
            transport, Tls12PipeDriver.DefaultSettings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None);
        await server.HandshakeAsync();
        await using Tls12ClientStream stream = (await connecting).Stream!;

        await server.SendAsync(TlsContentType.ApplicationData, First);
        await server.SendAsync(TlsContentType.ApplicationData, Second);

        await AssertNothingIsLostAsync(stream, transport, bytesArrived);
    }

    [TestMethod]
    public async Task Tls13_TransportEndsAfterACancelledRead_ReportsTheEndInsideTheRecord()
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        using Tls13RecordLayer layer = new(clientEnd, null!, _ => { });
        await serverEnd.WriteAsync((byte[])[23, 3, 3, 0, 32, 1, 2]);
        using CancellationTokenSource cancelling = new();
        Task<byte[]?> read = layer.ReceiveAsync(cancelling.Token);
        await cancelling.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => read);
        await serverEnd.DisposeAsync();

        byte[]? record = await layer.ReceiveAsync(CancellationToken.None);

        Assert.IsNull(record);
        Assert.IsTrue(layer.EndedInsideRecord);
    }

    // Two cancelled reads, so that a read taken up again and cancelled once more loses nothing either.
    private async Task AssertNothingIsLostAsync(Stream stream, PartlyArrivedTransport transport, int bytesArrived)
    {
        byte[] received = new byte[First.Length + Second.Length];
        transport.LetArrive(bytesArrived);
        await AssertCancelledAsync(stream);
        transport.LetArrive(1);
        await AssertCancelledAsync(stream);
        transport.LetTheRestArrive();

        await stream.ReadExactlyAsync(received);

        Diagnostics.Act("received", System.Text.Encoding.ASCII.GetString(received));
        CollectionAssert.AreEqual((byte[])[.. First, .. Second], received);
    }

    private static async Task AssertCancelledAsync(Stream stream)
    {
        using CancellationTokenSource cancelling = new();
        Task<int> read = stream.ReadAsync(new byte[100], cancelling.Token).AsTask();
        Assert.IsFalse(read.IsCompleted);
        await cancelling.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => read);
    }
}
