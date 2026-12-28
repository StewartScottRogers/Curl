using System.Net;
using System.Net.Sockets;
using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;

var pki = new OcspTestPki();
File.WriteAllText(args[0] + "/ca.pem", pki.Ca.ExportCertificatePem());
var good = pki.Response(DateTimeOffset.UtcNow).Build();
(int Port, string Name, byte[]? Staple)[] cases =
[
    (6000, "none", null), (6001, "good", good), (6002, "garbage", [1, 2, 3, 4]), (6003, "truncated", good[..^20]), (6004, "trailing", [.. good, 0, 0]),
    (6005, "revoked", (pki.Response(DateTimeOffset.UtcNow) with { CertStatus = Curl.Tls.OcspStapleStatus.Revoked, RevocationReason = 1 }).Build()),
    (6006, "trylater", (pki.Response(DateTimeOffset.UtcNow) with { ResponseStatus = 3, OmitResponseBytes = true }).Build()),
    (6007, "nullbyte", [0]), (6008, "innergarbage", [0x30, 0x16, 0x0A, 1, 0, 0xA0, 0x11, 0x30, 0x0F, 6, 9, 0x2B, 6, 1, 5, 5, 7, 0x30, 1, 1, 4, 2, 1, 2]), (6009, "othertype", [0x30, 0x16, 0x0A, 1, 0, 0xA0, 0x11, 0x30, 0x0F, 6, 9, 0x2B, 6, 1, 5, 5, 7, 0x30, 1, 2, 4, 2, 1, 2]), (6010, "successwithoutbytes", [0x30, 3, 0x0A, 1, 0]),
];
await Task.WhenAll(cases.Select(Serve));

async Task Serve((int Port, string Name, byte[]? Staple) c)
{
    using var socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, c.Port));
    if (OperatingSystem.IsWindows()) { socket.Client.IOControl(-1744830452, [0], null); }
    var servers = new Dictionary<IPEndPoint, QuicTestServer>();
    while (true)
    {
        var received = await socket.ReceiveAsync();
        if (!servers.TryGetValue(received.RemoteEndPoint, out var server))
        {
            servers[received.RemoteEndPoint] = server = new QuicTestServer { PresentedCertificate = (pki.Leaf.RawData, pki.LeafKey), IssuerCertificates = [pki.Ca.RawData], StapledOcspResponse = c.Staple, ConfigureTransportParameters = q => q with { InitialMaxStreamsUni = 100, InitialMaxStreamsBidi = 100, InitialMaxStreamDataUni = 1 << 18, InitialMaxStreamDataBidiLocal = 1 << 18, InitialMaxStreamDataBidiRemote = 1 << 18 } };
        }

        try
        {
            foreach (var answer in server.Receive(received.Buffer)) { await socket.SendAsync(answer, received.RemoteEndPoint); }
            foreach (var close in server.ClientPackets.SelectMany(p => p.Frames).OfType<Curl.Quic.QuicConnectionCloseFrame>().Take(1)) { Console.WriteLine($"{c.Name} {received.RemoteEndPoint.Port} close {close.ErrorCode:x}"); }
        }
        catch (Exception e) { Console.WriteLine($"{c.Name} {e.GetType().Name} {e.Message}"); }
    }
}

namespace Curl.Networking.Fakes
{
    internal static class CollectionAssert
    {
        public static void AreEqual(System.Collections.ICollection e, System.Collections.ICollection a, string? m = null) { if (!e.Cast<object>().SequenceEqual(a.Cast<object>())) { throw new InvalidOperationException("collections differ " + m); } }
    }

    internal static class Assert
    {
        public static void AreEqual<T>(T expected, T actual, string? message = null) { if (!Equals(expected, actual)) { throw new InvalidOperationException($"expected {expected}, got {actual} {message}"); } }
        public static void IsTrue(bool value, string? message = null) { if (!value) { throw new InvalidOperationException("false " + message); } }
        public static void IsNotNull(object? value, string? message = null) { if (value is null) { throw new InvalidOperationException("null " + message); } }
    }
}
