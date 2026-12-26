using System.Buffers.Binary;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
// usage: mock <port> [window-update-batch] ; early405 when path has "early"
int port = int.Parse(args[0]);
string mode = args.FirstOrDefault(a => a is "now" or "data" or "never") ?? "now"; bool early = args.Contains("early"), plain = args.Contains("plain");
using RSA rsa = RSA.Create(2048);
var req = new CertificateRequest("CN=127.0.0.1", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
using var tmp = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
var cert = X509CertificateLoader.LoadPkcs12(tmp.Export(X509ContentType.Pfx), null);
var l = new TcpListener(IPAddress.Loopback, port); l.Start(512); Console.WriteLine("ready");
while (true) { var c = await l.AcceptTcpClientAsync(); _ = Task.Run(() => Serve(c)); }
async Task Serve(TcpClient c)
{
    try
    {
        c.NoDelay = true;
        Stream s = c.GetStream();
        if (!plain)
        {
            var ssl = new SslStream(s);
            await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = cert, ApplicationProtocols = [SslApplicationProtocol.Http2] });
            s = ssl;
        }
        var b = new byte[24]; await s.ReadExactlyAsync(b);
        await s.WriteAsync(new byte[] { 0, 0, 6, 4, 0, 0, 0, 0, 0, 0, 3, 0, 0, 0, 100 });
        var md = new Dictionary<int, (IncrementalHash h, long n)>(); var done = new HashSet<int>(); var reset = new HashSet<int>();
        var head = new byte[9];
        while (true)
        {
            try { await s.ReadExactlyAsync(head); } catch (EndOfStreamException) { break; }
            int len = head[0] << 16 | head[1] << 8 | head[2], type = head[3], flags = head[4], id = BinaryPrimitives.ReadInt32BigEndian(head.AsSpan(5));
            var p = new byte[len]; await s.ReadExactlyAsync(p);
            if (type == 4 && (flags & 1) == 0) await s.WriteAsync(new byte[] { 0, 0, 0, 4, 1, 0, 0, 0, 0 });
            if (type == 1)
            {
                md[id] = (IncrementalHash.CreateHash(HashAlgorithmName.MD5), 0);
                if (early)
                {
                    await s.WriteAsync((byte[])[.. F(1, 4, id, [0x08, 3, (byte)'4', (byte)'0', (byte)'5']), .. F(0, 1, id, "no\n"u8.ToArray())]);
                    if (mode == "now") await s.WriteAsync(F(3, 0, id, [0, 0, 0, 0])); done.Add(id);
                }
            }
            if (type == 0 && !done.Contains(id) && md.TryGetValue(id, out var e))
            {
                e.h.AppendData(p); md[id] = (e.h, e.n + len);
                if (len > 0) { var inc = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(inc, len); await s.WriteAsync((byte[])[.. F(8, 0, 0, inc), .. F(8, 0, id, inc)]); }
            }
            if (mode == "data" && type == 0 && done.Contains(id) && reset.Add(id)) await s.WriteAsync(F(3, 0, id, [0, 0, 0, 0]));
            if (type == 0 && done.Contains(id) && len > 0) { var inc = new byte[4]; BinaryPrimitives.WriteInt32BigEndian(inc, len); await s.WriteAsync(F(8, 0, 0, inc)); }
            if (type is 0 or 1 && (flags & 1) != 0 && !done.Contains(id))
            {
                var t = md[id]; var body = System.Text.Encoding.ASCII.GetBytes($"{Convert.ToHexStringLower(t.h.GetHashAndReset())} {t.n}\n");
                await s.WriteAsync((byte[])[.. F(1, 4, id, [0x88]), .. F(0, 1, id, body)]);
            }
            if (type == 7) break;
        }
    }
    catch (Exception e) when (e is IOException or SocketException or System.Security.Authentication.AuthenticationException) { }
    finally { c.Dispose(); }
}
static byte[] F(int type, int flags, int id, byte[] p) => [(byte)(p.Length >> 16), (byte)(p.Length >> 8), (byte)p.Length, (byte)type, (byte)flags, (byte)(id >> 24), (byte)(id >> 16), (byte)(id >> 8), (byte)id, .. p];
