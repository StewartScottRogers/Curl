$ErrorActionPreference='Stop'
$d='Z:/repos/Curl.lanes/lane-3/'
function Edit-Text($file,[string[]]$pairs){ $p=$d+$file; $t=[IO.File]::ReadAllText($p); $crlf=$t.Contains("`r`n"); $t=$t.Replace("`r`n","`n")
 for($i=0;$i -lt $pairs.Count;$i+=2){ $o=$pairs[$i].Replace("`r`n","`n"); $n=$pairs[$i+1].Replace("`r`n","`n"); $c=($t.Length-$t.Replace($o,'').Length)/$o.Length; if($c -ne 1){throw "$file pair $($i/2) found $c"}; $t=$t.Replace($o,$n)}
 if($crlf){$t=$t.Replace("`n","`r`n")}; [IO.File]::WriteAllText($p,$t); "$file ok" }
$l='Transfer/Networking/Curl.Networking.UnitLibrary/'; $u='Transfer/Networking/Curl.Networking.UnitTests/'
[IO.File]::WriteAllText($d+$l+'ServerCertificateVerification.WindowsStoreImport.cs', @'
using System.Security.Cryptography.X509Certificates;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The Windows stores as curl's LibreSSL build reads them for a QUIC connect (ADR-1899). It copies their certificates into a store
/// of its own and leaves out each whose key usage does not include signing certificates; Windows trusts such a root too, so a chain
/// that ends at one is refused here.
/// </summary>
internal sealed partial class ServerCertificateVerification
{
    private static readonly (CurlExitCode ExitCode, string Message) RootCurlDoesNotImportRefusal = (CurlExitCode.PeerFailedVerification, UnableToGetLocalIssuerRefusal);

    private bool EndsAtARootCurlDoesNotImport(X509Chain? chain, X509Certificate2Collection anchorsBesideSystemStore) =>
        IsOverQuic
        && (matchesSchannelBuild || TrustsOwnRootsBesideTheWindowsStores)
        && !IsImportedFromTheWindowsStores(chain!.ChainElements[^1].Certificate)
        && !ChainLeadsToAnyOf(chain, anchorsBesideSystemStore);

    private static bool IsImportedFromTheWindowsStores(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509KeyUsageExtension>().All(usage => usage.KeyUsages.HasFlag(X509KeyUsageFlags.KeyCertSign));
}

'@.Replace("`r`n","`n").TrimEnd("`n")+"`n")
Edit-Text ($l+'ServerCertificateVerification.cs') @('        return RevocationListVerdict(observed, chain, anchorsBesideSystemStore, revocationLists);
    }','        return EndsAtARootCurlDoesNotImport(chain, anchorsBesideSystemStore)
            ? (observed with { VerifyResult = OpenSslVerifyResult.Unspecified }, RootCurlDoesNotImportRefusal)
            : RevocationListVerdict(observed, chain, anchorsBesideSystemStore, revocationLists);
    }')
Edit-Text ($l+'Internals.md') @('so its lists apply to a chain the Windows stores trust (ADR-1897).','so its lists apply to a chain the Windows stores trust (ADR-1897). A root of those stores whose key usage lacks
certificate signing is not trusted over QUIC, because curl does not import it (`EndsAtARootCurlDoesNotImport`, ADR-1899).')
Edit-Text ($u+'TcpConnectorQuicTests.NativeCaStore.cs') @('    private static ServerCertificateVerification BesideTheWindowsStores(','    // curl leaves a certificate of the Windows stores out when its key usage does not include signing certificates, as the .NET
    // development certificate''s does not, and takes any that --cacert names (measured with curl 8.24.0, ADR-1899).
    [TestMethod]
    [DataRow(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, "Windows stores", CurlExitCode.PeerFailedVerification)]
    [DataRow(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, "Windows stores, --ca-native", CurlExitCode.PeerFailedVerification)]
    [DataRow(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, "--cacert, --ca-native", CurlExitCode.Ok)]
    [DataRow(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, "Windows stores, over TCP", CurlExitCode.Ok)]
    [DataRow(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyCertSign, "Windows stores", CurlExitCode.Ok)]
    [DataRow(X509KeyUsageFlags.None, "Windows stores", CurlExitCode.Ok)]
    [DataRow(X509KeyUsageFlags.None, "Windows stores, --ca-native", CurlExitCode.Ok)]
    public void Judge_ASelfSignedServerCertificateTheWindowsStoresTrust_IsTrustedOnlyWhenCurlImportsIt(X509KeyUsageFlags usage, string trust, CurlExitCode expected)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        if (usage != X509KeyUsageFlags.None)
        {
            request.CertificateExtensions.Add(new X509KeyUsageExtension(usage, true));
        }

        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(30));
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.CustomTrustStore.Add(certificate);
        Assert.IsTrue(chain.Build(certificate));
        var verification = trust.EndsWith("--ca-native", StringComparison.Ordinal)
            ? BesideTheWindowsStores(new TlsClientOptions { UsesNativeCaStore = true })
            : new ServerCertificateVerification(new TlsClientOptions(), matchesSchannelBuild: true, TimeProvider.System) { IsOverQuic = !trust.EndsWith("TCP", StringComparison.Ordinal) };

        var (observed, failure) = verification.Judge(SslPolicyErrors.None, chain, "localhost", trust.StartsWith("--cacert", StringComparison.Ordinal) ? [certificate] : [], null, [certificate.RawData]);

        Assert.AreEqual(expected, failure?.ExitCode ?? CurlExitCode.Ok);
        Assert.AreEqual(expected == CurlExitCode.Ok ? OpenSslVerifyResult.Ok : OpenSslVerifyResult.Unspecified, observed.VerifyResult);
    }

    private static ServerCertificateVerification BesideTheWindowsStores(')
[IO.File]::WriteAllText($d+'Documentation/Planning/Decisions/ADR-1899-over-http-3-on-windows-a-store-root-that-may-not-sign-certificates-is-not-trusted.md', @'
# ADR-1899: over HTTP/3 on Windows a store root that may not sign certificates is not trusted

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1867

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7323.

## Context

The .NET development certificate is self-signed, is no CA, and stands in the Windows root store of a developer's computer. Over HTTP/3 on
Windows curl 8.24.0 (LibreSSL 4.4.1) refuses a server that sends it with exit 60, with and without `--ca-native`; Curl accepted it (ADR-1896).

Measured on 2026-12-24 on Windows with `--http3-only` against servers on the same computer, each with a self-signed certificate for `localhost`:

| The certificate | no option | `--cacert` names it, with or without `--ca-native` |
|---|---|---|
| a CA whose key usage signs certificates, or has no key usage | 60 | 0 |
| a CA without certificate signing in its key usage | 60 | 0 |
| no CA, with no key usage | 60 | 0 |
| no CA, with the development certificate's extensions | 60 | 0 |
| a CA for client authentication only | 60 | 0 |

None of these is in a Windows store, so the first column shows only that nothing trusts them. LibreSSL itself therefore does not mind a
self-signed server certificate. curl does the refusing: it copies the certificates of the Windows `ROOT` and `CA` stores into LibreSSL's store,
and its source (`ossl_win_load_store` in `lib/vtls/openssl.c`) leaves out each whose key usage is present without certificate signing. The
development certificate's holds digital signature and key encipherment only.

Not measured, because no store may be changed for it: a self-signed certificate in a Windows store that curl does import. This
computer's stores hold none for `localhost` whose key this computer could serve. That such a one is accepted is read from the source
and from the `--cacert` column.

## Decision

- Over QUIC on the Windows build a chain the Windows stores trust is refused with exit 60 when its root has a key usage without certificate
  signing, unless `--cacert` or `--capath` leads to it. The rule is the same for a server certificate that is its own root and for a CA.
- Over TCP the Schannel build still accepts it.
- curl also leaves out a certificate whose extended key usage lacks server authentication. Windows refuses a chain under such a root already.

## Consequences

- `curl --http3-only https://localhost:<port>/` on Windows refuses a development server with the .NET development certificate, as curl does. `-k` or
  `--cacert` with that certificate reaches it.

'@.Replace("`r`n","`n").TrimEnd("`n")+"`n")
$r=$d+'Documentation/Planning/Decisions/README.md'
[IO.File]::AppendAllText($r, "| [1899](ADR-1899-over-http-3-on-windows-a-store-root-that-may-not-sign-certificates-is-not-trusted.md) | Over HTTP/3 on Windows a chain the Windows stores trust is refused with exit 60 when its root's key usage lacks certificate signing, as the .NET development certificate's does, because curl 8.24.0 does not import it (BL-7323; amends ADR-1867) | Accepted | 2026-12-24 |`r`n")
