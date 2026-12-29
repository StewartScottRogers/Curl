using System.Net.Security;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Tls;
using Microsoft.Win32;

namespace Curl.Networking;

public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task TemporaryDiagnosticOfTheRunnersTlsSettings()
    {
#pragma warning disable CA1416
        var lines = new List<string>();
        void Show(string key, string name)
        {
            var value = Registry.GetValue($@"HKEY_LOCAL_MACHINE\{key}", name, null);
            lines.Add($"DIAG {key}\\{name} = {(value is string[] many ? string.Join(",", many) : value ?? "(none)")}");
        }

        foreach (var key in new[] { WindowsTlsPolicy.GroupPolicyKey, WindowsTlsPolicy.LocalKey })
        {
            Show(key, "Functions");
            Show(key, "EccCurves");
        }

        Show(WindowsTlsPolicy.DeviceManagementKey, "CipherSuites");
        Show(WindowsTlsPolicy.LocalSignatureKey, "Functions");
        Show(WindowsTlsPolicy.FipsKey, "Enabled");
        Show(WindowsTlsPolicy.FipsKey, "MDMEnabled");
        foreach (var version in new[] { "1.0", "1.1", "1.2", "1.3" })
        {
            Show($@"{WindowsTlsPolicy.SchannelKey}\Protocols\TLS {version}\Client", "Enabled");
            Show($@"{WindowsTlsPolicy.SchannelKey}\Protocols\TLS {version}\Client", "DisabledByDefault");
        }

        foreach (var algorithm in WindowsTlsPolicy.AlgorithmKeys)
        {
            Show($@"{WindowsTlsPolicy.SchannelKey}\{algorithm}", "Enabled");
        }
#pragma warning restore CA1416
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var captured = Task.Run(async () =>
        {
            var header = new byte[5];
            await server.ReadExactlyAsync(header);
            var body = new byte[(header[3] << 8) | header[4]];
            await server.ReadExactlyAsync(body);
            await server.DisposeAsync();
            return ClientHello.Decode(body[4..]).Value;
        });
        await using var sslStream = new SslStream(client);
        await Assert.ThrowsAsync<Exception>(() => sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "localhost", EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13 }));
        Describe("SslStream", await captured);
        Describe("hand-built", DecodeClientHello(await CaptureClientHelloAsync(new TlsClientOptions(), SchannelBuild, ProfileHost, Http11, windowsPolicy: WindowsTlsPolicy.ForBuild(true))));
        Assert.Fail(string.Join("\n", lines));

        void Describe(string who, ClientHello hello) => lines.Add(
            $"DIAG {who}: suites {Hexadecimal(hello.CipherSuites)}; groups {Hexadecimal(SupportedGroupsExtension.Decode(ExtensionData(hello, TlsExtensionType.SupportedGroups)).Value)}; shares {Hexadecimal(KeySharesOf(hello).Select(share => share.Group))}; schemes {Hexadecimal(SignatureAlgorithmsExtension.Decode(ExtensionData(hello, TlsExtensionType.SignatureAlgorithms)).Value)}");
    }
}
