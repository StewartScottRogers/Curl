$ErrorActionPreference='Stop'
$d='Z:/repos/Curl.lanes/lane-3/'
function Edit-Text($file,[string[]]$pairs){ $p=$d+$file; $t=[IO.File]::ReadAllText($p); $crlf=$t.Contains("`r`n"); $t=$t.Replace("`r`n","`n")
 for($i=0;$i -lt $pairs.Count;$i+=2){ $o=$pairs[$i].Replace("`r`n","`n"); $n=$pairs[$i+1].Replace("`r`n","`n"); $c=($t.Length-$t.Replace($o,'').Length)/$o.Length; if($c -ne 1){throw "$file pair $($i/2) found $c"}; $t=$t.Replace($o,$n)}
 if($crlf){$t=$t.Replace("`n","`r`n")}; [IO.File]::WriteAllText($p,$t); "$file ok" }
$l='Transfer/Networking/Curl.Networking.UnitLibrary/'; $u='Transfer/Networking/Curl.Networking.UnitTests/'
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
