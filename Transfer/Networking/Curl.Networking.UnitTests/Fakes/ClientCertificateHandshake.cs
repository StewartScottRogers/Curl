using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Protocol.Abstractions;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking.Fakes;

/// <summary>
/// A handshake between the platform's TLS client, as <see cref="SslStreamTlsProvider" /> runs it, and an <see cref="SslStream" />
/// server that asks for a client certificate and takes any.
/// </summary>
internal static class ClientCertificateHandshake
{
    /// <summary>The passphrase of <see cref="ClientPkcs12" />'s file.</summary>
    public const string Passphrase = "secret";

    /// <summary>Runs the handshake and exchanges one byte each way.</summary>
    /// <param name="options">The client's settings, which name its certificate.</param>
    /// <param name="version">The one TLS version the server takes.</param>
    /// <param name="client">The client's end of the connection.</param>
    /// <param name="server">The server's end of the connection.</param>
    /// <returns>The client's result, and the thumbprint of the certificate the server received, or <see langword="null" />.</returns>
    public static async Task<(CurlExitCode ExitCode, string? ErrorMessage, string? ReceivedThumbprint)> RunAsync(
        TlsClientOptions options,
        SslProtocols version,
        Stream client,
        Stream server)
    {
        using var serverCertificate = ServerCertificate();
        string? received = null;
        var serverTask = Task.Run(async () =>
        {
            await using var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = serverCertificate,
                EnabledSslProtocols = version,
                ClientCertificateRequired = true,
                RemoteCertificateValidationCallback = (_, certificate, _, _) =>
                {
                    received = certificate?.GetCertHashString();
                    return true;
                },
            });
            await sslStream.WriteAsync(new byte[1]);
            await sslStream.ReadExactlyAsync(new byte[1]);
        });

        var provider = new SslStreamTlsProvider(options with { Insecure = true }, matchesSchannelBuild: true, TimeProvider.System, new FakeClientCertificateStore());
        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);
        if (result.Connection is { } connection)
        {
            await connection.ReadAsync(new byte[1], CancellationToken.None);
            await connection.WriteAsync(new byte[1], CancellationToken.None);
            await serverTask;
            await connection.DisposeAsync();
        }

        return (result.ExitCode, result.ErrorMessage, received);
    }

    /// <summary>Creates a client's self-signed certificate, with its key, as a PKCS#12 file.</summary>
    /// <param name="keyAlgorithm"><c>RSA</c> or <c>EC</c>.</param>
    /// <returns>The file and the certificate's thumbprint.</returns>
    public static (byte[] Pkcs12, string Thumbprint) ClientPkcs12(string keyAlgorithm)
    {
        using var certificate = keyAlgorithm == "RSA" ? SelfSignedRsa("CN=client") : SelfSignedEc("CN=client");
        return (certificate.Export(X509ContentType.Pkcs12, Passphrase), certificate.Thumbprint);
    }

    private static X509Certificate2 SelfSignedEc(string subject)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return new CertificateRequest(subject, key, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    private static X509Certificate2 SelfSignedRsa(string subject)
    {
        using var key = RSA.Create(2048);
        return new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    private static X509Certificate2 ServerCertificate()
    {
        using var ephemeral = SelfSignedRsa("CN=localhost");
        return Curl.Testing.TestServerCertificateKeys.Persist(ephemeral);
    }
}
