using System.Collections.Concurrent;
using System.Net.Security;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Whether a connection of <see cref="SslStreamTlsProvider" /> says the server asked for a client
/// certificate (BL-7389). .NET calls its certificate selection callback before the handshake too,
/// which is not such a request; the Schannel build words a reset as an aborted receive only after a
/// real one.
/// </summary>
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task ServerRequestedClientCertificate_AfterTheHandshake_IsWhetherTheServerAsked(bool asks, bool withCert)
    {
        var options = new TlsClientOptions(Insecure: true);
        if (withCert)
        {
            // SslStream presents a certificate of a Windows store alone (ADR-2034).
            options = ClientCertificate($@"CurrentUser\MY\{s_clientCertificate.Thumbprint}");
        }

        // BL-7559: this handshake failed once on GitHub's Windows runner and left no inner
        // exception to say why, so the exceptions of both sides are kept for the failure message.
        using var thrown = new ThrownExceptions();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await using var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = s_serverCertificate,
                ClientCertificateRequired = asks,
                RemoteCertificateValidationCallback = static (_, _, _, _) => true,
            });
        });
        var provider = new SslStreamTlsProvider(options, matchesSchannelBuild: true, TimeProvider.System, StoreHoldingTheClientCertificate());

        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);
        if (result.ExitCode != CurlExitCode.Ok)
        {
            // The client has closed its end, so the server's handshake ends too.
            await serverTask.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            Assert.Fail($"{result.ExitCode}: {result.ErrorMessage}\nServer: {serverTask.Exception?.ToString() ?? "no exception"}\nThrown by either side:\n{thrown}");
        }

        await serverTask;
        var requested = ((SslStreamConnection)result.Connection!).ServerRequestedClientCertificate();
        await result.Connection!.DisposeAsync();

        Diagnostics.Assert("server asked for a client certificate", asks, requested);
        Assert.AreEqual(asks, requested);
    }

    // Keeps each exception thrown on the constructing test's own async flow, inner exceptions
    // included: the provider's result carries only curl's words for a failed handshake. It costs
    // nothing while nothing is thrown.
    private sealed class ThrownExceptions : IDisposable
    {
        private readonly AsyncLocal<bool> _isThisFlow = new();
        private readonly ConcurrentQueue<Exception> _thrown = new();

        public ThrownExceptions()
        {
            _isThisFlow.Value = true;
            AppDomain.CurrentDomain.FirstChanceException += Keep;
        }

        public void Dispose() => AppDomain.CurrentDomain.FirstChanceException -= Keep;

        public override string ToString() => string.Join("\n", _thrown);

        private void Keep(object? sender, FirstChanceExceptionEventArgs thrown)
        {
            if (_isThisFlow.Value)
            {
                _thrown.Enqueue(thrown.Exception);
            }
        }
    }
}
