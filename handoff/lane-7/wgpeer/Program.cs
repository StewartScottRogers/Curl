// wgpeer <udp port> <conf path> <log>: a WireGuard responder that forwards TCP and UDP inside the tunnel; 10.66.0.1 is 127.0.0.1, any other address is itself.
global using static AssertShim;
using System.Collections.Concurrent; using System.Net; using System.Net.Sockets; using System.Security.Cryptography;
using Curl.Cryptography; using Curl.Extension.WireGuard.IpStack; using Curl.Extension.WireGuard.IpStack.Udp; using Curl.Extension.WireGuard.Messages; using Curl.Extension.WireGuard.UnitTests.Noise;
int port = int.Parse(args[0]); string log = args[2]; object gate = new(); void Log(string t) { lock (gate) File.AppendAllText(log, t + "\n"); }
var clientKey = WireGuardTestResponder.NewKey(8); var serverKey = WireGuardTestResponder.NewKey(16); byte[] Pub(byte[] k) { var p = new byte[32]; X25519.ComputePublicKey(k, p); return p; }
File.WriteAllText(args[1], $"[Interface]\nPrivateKey = {Convert.ToBase64String(clientKey)}\nAddress = 10.66.0.2/32\nDNS = 1.1.1.1\n[Peer]\nPublicKey = {Convert.ToBase64String(Pub(serverKey))}\nEndpoint = 127.0.0.1:{port}\nAllowedIPs = 0.0.0.0/0\n");
var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, port)); if (OperatingSystem.IsWindows()) udp.Client.IOControl(unchecked((int)0x9800000C), [0], null);
var sessions = new ConcurrentDictionary<IPEndPoint, Session>(); Log("ready");
IPEndPoint Upstream(IPAddress a, int p) => new(a.ToString() == "10.66.0.1" ? IPAddress.Loopback : a, p);
IPEndPoint From(IPEndPoint to) => new(IPAddress.IsLoopback(to.Address) ? IPAddress.Parse("127.0.0.66") : IPAddress.Any, 0);
while (true)
{
    UdpReceiveResult d; try { d = await udp.ReceiveAsync(); } catch (SocketException) { continue; }
    try
    {
        if (d.Buffer[0] == 1) { var s = new Session(new WireGuardTestResponder(serverKey, Pub(clientKey), new byte[32]), d.RemoteEndPoint); bool ok = s.R.TryConsumeInitiation(d.Buffer); HandshakeInitiationMessage.TryDecode(d.Buffer, out var m); s.Index = m.SenderIndex; sessions[d.RemoteEndPoint] = s; Log($"handshake {ok}"); await udp.SendAsync(s.R.CreateResponse(WireGuardTestResponder.NewKey(24)), d.RemoteEndPoint); continue; }
        if (d.Buffer[0] != 4 || !sessions.TryGetValue(d.RemoteEndPoint, out var ses)) continue;
        var plain = ses.R.OpenTransport(d.Buffer); if (plain is null || plain.Length == 0 || !IpPacketCodec.TryParse(plain, out var ip)) continue;
        if (ip.Protocol == 17 && UdpDatagramCodec.TryParse(ip, out var u)) { _ = Task.Run(() => Udp(ses, ip, u)); continue; }
        if (ip.Protocol == 6 && TcpSegmentCodec.TryParse(ip.Payload, ip.Source, ip.Destination, out var t)) await Tcp(ses, ip, t);
    }
    catch (Exception e) { Log($"error {e.Message}"); }
}
void Send(Session s, byte[] packet) { lock (s) { var padded = new byte[(packet.Length + 15) / 16 * 16]; packet.CopyTo(padded, 0); udp.Send(s.R.SealTransport(s.Index, s.Counter++, padded), s.Remote); } }
async Task Udp(Session s, IpPacket ip, UdpDatagram u) { var to = Upstream(ip.Destination, u.DestinationPort); Log($"udp {ip.Destination}:{u.DestinationPort}"); using var c = new UdpClient(From(to)); await c.SendAsync(u.Payload, to); var cts = new CancellationTokenSource(4000); try { var r = await c.ReceiveAsync(cts.Token); Send(s, IpPacketCodec.Build(new IpPacket(ip.Destination, ip.Source, 17, UdpDatagramCodec.Build(new(ip.Destination, u.DestinationPort), new(ip.Source, u.SourcePort), r.Buffer)))); } catch (Exception e) { Log($"udp none {e.GetType().Name}"); } }
async Task Tcp(Session s, IpPacket ip, TcpSegment t)
{
    var id = (t.SourcePort, ip.Destination.ToString(), t.DestinationPort);
    void Reply(Conn c, TcpFlags f, byte[] body) { lock (c) { Send(s, IpPacketCodec.Build(new IpPacket(ip.Destination, ip.Source, 6, TcpSegmentCodec.Build(new TcpSegment(t.DestinationPort, t.SourcePort, c.Seq, c.Ack, f, 65535, f.HasFlag(TcpFlags.Syn) ? (ushort)1200 : null, body), ip.Destination, ip.Source)))); c.Seq += (uint)body.Length + (f.HasFlag(TcpFlags.Syn) || f.HasFlag(TcpFlags.Fin) ? 1u : 0u); } }
    if (t.Flags.HasFlag(TcpFlags.Syn))
    {
        if (s.Conns.ContainsKey(id)) return; var to = Upstream(ip.Destination, t.DestinationPort); Log($"tcp {ip.Destination}:{t.DestinationPort}");
        var c = new Conn { Seq = 7000, Ack = t.SequenceNumber + 1, Up = new TcpClient(From(to)) }; s.Conns[id] = c;
        try { await c.Up.ConnectAsync(to); } catch { Reply(c, TcpFlags.Rst | TcpFlags.Ack, []); return; }
        Reply(c, TcpFlags.Syn | TcpFlags.Ack, []);
        _ = Task.Run(async () => { var b = new byte[1000]; int n; try { var g = c.Up.GetStream(); while ((n = await g.ReadAsync(b)) > 0) { Reply(c, TcpFlags.Ack | TcpFlags.Psh, b[..n]); await Task.Delay(1); } } catch { } Reply(c, TcpFlags.Fin | TcpFlags.Ack, []); });
        return;
    }
    if (!s.Conns.TryGetValue(id, out var k)) return;
    if (t.Flags.HasFlag(TcpFlags.Rst)) { k.Up.Dispose(); return; }
    if (t.SequenceNumber != k.Ack) { if (t.Payload.Length > 0) Reply(k, TcpFlags.Ack, []); return; }
    if (t.Payload.Length > 0) { try { await k.Up.GetStream().WriteAsync(t.Payload); } catch { } }
    if (t.Payload.Length > 0 || t.Flags.HasFlag(TcpFlags.Fin)) { lock (k) k.Ack += (uint)t.Payload.Length + (t.Flags.HasFlag(TcpFlags.Fin) ? 1u : 0u); Reply(k, TcpFlags.Ack, []); if (t.Flags.HasFlag(TcpFlags.Fin)) try { k.Up.Client.Shutdown(SocketShutdown.Send); } catch { } }
}
class Conn { public uint Seq, Ack; public TcpClient Up; }
class Session(WireGuardTestResponder r, IPEndPoint remote) { public WireGuardTestResponder R = r; public IPEndPoint Remote = remote; public uint Index; public ulong Counter; public ConcurrentDictionary<(ushort, string, ushort), Conn> Conns = new(); }
public static class AssertShim { public static class Assert { public static void IsTrue(bool v) { if (!v) throw new Exception("assert"); } } }
