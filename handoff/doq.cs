#:property PublishAot=false
using System.Net;
using System.Net.Quic;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

// usage: doq <port> <directory>: writes ca.pem (signs the server) and other-ca.pem, answers every A query with 127.0.0.1.
var now = DateTimeOffset.UtcNow;
X509Certificate2 NewCa(string name, out ECDsa key)
{
    key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    var request = new CertificateRequest("CN=" + name, key, HashAlgorithmName.SHA256);
    request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
    request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
    request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
    return request.CreateSelfSigned(now.AddDays(-1), now.AddDays(2));
}

var ca = NewCa("Lane 6 test CA", out _);
File.WriteAllText(Path.Combine(args[1], "ca.pem"), ca.ExportCertificatePem());
File.WriteAllText(Path.Combine(args[1], "other-ca.pem"), NewCa("Another CA", out _).ExportCertificatePem());
var leafKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
var leafRequest = new CertificateRequest("CN=localhost", leafKey, HashAlgorithmName.SHA256);
var names = new SubjectAlternativeNameBuilder();
names.AddDnsName("localhost");
names.AddIpAddress(IPAddress.Loopback);
leafRequest.CertificateExtensions.Add(names.Build());
leafRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
leafRequest.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(ca, true, false));
using var issued = leafRequest.Create(ca, now.AddHours(-1), now.AddDays(1), [1, 2, 3, 4]);
using var withKey = issued.CopyWithPrivateKey(leafKey);
var leaf = X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pfx), null);

var listener = await QuicListener.ListenAsync(new QuicListenerOptions
{
    ListenEndPoint = new IPEndPoint(IPAddress.Loopback, int.Parse(args[0])),
    ApplicationProtocols = [new SslApplicationProtocol("doq")],
    ConnectionOptionsCallback = (_, _, _) => ValueTask.FromResult(new QuicServerConnectionOptions
    {
        DefaultStreamErrorCode = 0,
        DefaultCloseErrorCode = 0,
        MaxInboundBidirectionalStreams = 16,
        ServerAuthenticationOptions = new SslServerAuthenticationOptions { ApplicationProtocols = [new SslApplicationProtocol("doq")], ServerCertificate = leaf },
    }),
});
Console.WriteLine("ready");
while (true)
{
    try
    {
        var connection = await listener.AcceptConnectionAsync();
        _ = ServeAsync(connection);
    }
    catch (Exception error)
    {
        Console.WriteLine("handshake: " + error.Message);
    }
}

async Task ServeAsync(QuicConnection connection)
{
    try
    {
        while (true)
        {
            var stream = await connection.AcceptInboundStreamAsync();
            var length = new byte[2];
            await stream.ReadExactlyAsync(length);
            var query = new byte[(length[0] << 8) | length[1]];
            await stream.ReadExactlyAsync(query);
            var end = 12;
            while (query[end] != 0)
            {
                end += query[end] + 1;
            }

            var isA = query[end + 2] == 1;
            end += 5;
            List<byte> answer = [query[0], query[1], 0x81, 0x80, 0, 1, 0, (byte)(isA ? 1 : 0), 0, 0, 0, 0, .. query[12..end]];
            if (isA)
            {
                answer.AddRange([0xC0, 0x0C, 0, 1, 0, 1, 0, 0, 0, 60, 0, 4, 127, 0, 0, 1]);
            }

            Console.WriteLine($"query answered, type {query[end - 3]}");
            await stream.WriteAsync(new byte[] { (byte)(answer.Count >> 8), (byte)answer.Count, .. answer }, completeWrites: true);
        }
    }
    catch (Exception error)
    {
        Console.WriteLine("connection ended: " + error.Message);
    }
}
