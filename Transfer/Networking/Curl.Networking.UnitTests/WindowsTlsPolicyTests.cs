using System.Security;
using Curl.Networking.Fakes;

namespace Curl.Networking;

/// <summary>How the registry values an administrator sets for Windows' TLS are read (BL-7590, ADR-2042).</summary>
[TestClass]
public sealed class WindowsTlsPolicyTests
{
    private const string Tls12Client = WindowsTlsPolicy.SchannelKey + @"\Protocols\TLS 1.2\Client";

    [TestMethod]
    public void Read_NoSettings_AllowsEverything()
    {
        var policy = WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader());

        Assert.IsEmpty(policy.DisabledVersions);
        Assert.IsNull(policy.CipherSuites);
        Assert.IsNull(policy.Groups);
        Assert.IsNull(policy.SignatureAlgorithms);
        Assert.IsEmpty(policy.DisabledAlgorithms);
        Assert.IsFalse(policy.AllowsOnlyFipsGroups);
        Assert.AreEqual(1024, policy.MinimumRsaKeyExchangeBits);
    }

    [TestMethod]
    [DataRow("Enabled", 0, true)]
    [DataRow("Enabled", 1, false)]
    [DataRow("Enabled", -1, false)]
    [DataRow("Enabled", "1", true)]
    [DataRow("DisabledByDefault", 1, true)]
    [DataRow("DisabledByDefault", 0, false)]
    [DataRow("DisabledByDefault", "0", true)]
    public void Read_AVersionsClientKey_TurnsThatVersionOff(string name, object value, bool off)
    {
        var policy = WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader().With(Tls12Client, name, value));

        CollectionAssert.AreEqual(off ? new[] { TlsVersion.Tls12 } : [], policy.DisabledVersions.ToArray());
    }

    [TestMethod]
    [DataRow("", new TlsVersion[0])]
    [DataRow("1.0", new TlsVersion[0])]
    [DataRow("TLS1.2", new[] { TlsVersion.Tls10, TlsVersion.Tls11 })]
    [DataRow("1.3", new[] { TlsVersion.Tls10, TlsVersion.Tls11, TlsVersion.Tls12 })]
    [DataRow("newest", new[] { TlsVersion.Tls10, TlsVersion.Tls11, TlsVersion.Tls12 })]
    [DataRow(3, new[] { TlsVersion.Tls10, TlsVersion.Tls11, TlsVersion.Tls12 })]
    public void Read_TheDeviceManagementMinimum_TurnsTheVersionsBelowItOff(object value, TlsVersion[] off)
    {
        var policy = WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader().With(WindowsTlsPolicy.DeviceManagementVersionKey, "OverrideMinimumEnabledTLSVersionClient", value));

        CollectionAssert.AreEqual(off, policy.DisabledVersions.ToArray());
    }

    [TestMethod]
    public void Read_SuiteLists_GroupPolicyComesBeforeDeviceManagementAndThatBeforeTheLocalList()
    {
        var reader = new FakeWindowsTlsSettingsReader().With(WindowsTlsPolicy.LocalKey, "Functions", new[] { "LOCAL_A", "LOCAL_B" });
        CollectionAssert.AreEqual(new[] { "LOCAL_A", "LOCAL_B" }, WindowsTlsPolicy.Read(reader).CipherSuites!.ToArray());

        reader.With(WindowsTlsPolicy.DeviceManagementKey, "CipherSuites", "DEVICE_A;DEVICE_B");
        CollectionAssert.AreEqual(new[] { "DEVICE_A", "DEVICE_B" }, WindowsTlsPolicy.Read(reader).CipherSuites!.ToArray());

        reader.With(WindowsTlsPolicy.GroupPolicyKey, "Functions", "GROUP_A, GROUP_B,");
        CollectionAssert.AreEqual(new[] { "GROUP_A", "GROUP_B" }, WindowsTlsPolicy.Read(reader).CipherSuites!.ToArray());

        reader.With(WindowsTlsPolicy.GroupPolicyKey, "Functions", string.Empty);
        CollectionAssert.AreEqual(new[] { "DEVICE_A", "DEVICE_B" }, WindowsTlsPolicy.Read(reader).CipherSuites!.ToArray());
    }

    [TestMethod]
    public void Read_GroupLists_GroupPolicyComesBeforeTheLocalList()
    {
        var reader = new FakeWindowsTlsSettingsReader()
            .With(WindowsTlsPolicy.LocalKey, "EccCurves", new[] { "curve25519" })
            .With(WindowsTlsPolicy.GroupPolicyKey, "EccCurves", Array.Empty<string>());
        CollectionAssert.AreEqual(new[] { "curve25519" }, WindowsTlsPolicy.Read(reader).Groups!.ToArray());

        reader.With(WindowsTlsPolicy.GroupPolicyKey, "EccCurves", new[] { "NistP384" });
        CollectionAssert.AreEqual(new[] { "NistP384" }, WindowsTlsPolicy.Read(reader).Groups!.ToArray());
    }

    [TestMethod]
    public void Read_AnEmptyLocalList_AllowsNothing()
    {
        var policy = WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader().With(WindowsTlsPolicy.LocalKey, "Functions", Array.Empty<string>()));

        Assert.IsEmpty(policy.CipherSuites!);
    }

    [TestMethod]
    public void Read_TheOtherSettings_AreTaken()
    {
        var policy = WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader()
            .With(WindowsTlsPolicy.LocalSignatureKey, "Functions", new[] { "RSA/SHA256" })
            .With(WindowsTlsPolicy.SchannelKey + @"\Hashes\SHA", "Enabled", 0)
            .With(WindowsTlsPolicy.SchannelKey + @"\Ciphers\AES 128/128", "Enabled", -1)
            .With(WindowsTlsPolicy.SchannelKey + @"\KeyExchangeAlgorithms\PKCS", "ClientMinKeyBitLength", 3072));

        CollectionAssert.AreEqual(new[] { "RSA/SHA256" }, policy.SignatureAlgorithms!.ToArray());
        CollectionAssert.AreEqual(new[] { @"Hashes\SHA" }, policy.DisabledAlgorithms.ToArray());
        Assert.AreEqual(3072, policy.MinimumRsaKeyExchangeBits);
    }

    [TestMethod]
    [DataRow("Enabled", 1, true)]
    [DataRow("MDMEnabled", 1, true)]
    [DataRow("Enabled", 0, false)]
    public void Read_TheFipsMode_IsTaken(string name, int value, bool on) =>
        Assert.AreEqual(on, WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader().With(WindowsTlsPolicy.FipsKey, name, value)).AllowsOnlyFipsGroups);

    [TestMethod]
    [DataRow(typeof(SecurityException))]
    [DataRow(typeof(UnauthorizedAccessException))]
    [DataRow(typeof(IOException))]
    public void Read_ValuesThatMayNotBeRead_AllowNothingOfTheirKind(Type refusal)
    {
        var refused = Activator.CreateInstance(refusal)!;
        var policy = WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader()
            .With(Tls12Client, "Enabled", refused)
            .With(WindowsTlsPolicy.GroupPolicyKey, "Functions", refused)
            .With(WindowsTlsPolicy.LocalKey, "Functions", new[] { "LOCAL_A" })
            .With(WindowsTlsPolicy.LocalKey, "EccCurves", refused)
            .With(WindowsTlsPolicy.LocalSignatureKey, "Functions", refused)
            .With(WindowsTlsPolicy.SchannelKey + @"\Hashes\SHA", "Enabled", refused)
            .With(WindowsTlsPolicy.FipsKey, "Enabled", refused)
            .With(WindowsTlsPolicy.SchannelKey + @"\KeyExchangeAlgorithms\PKCS", "ClientMinKeyBitLength", refused));

        CollectionAssert.AreEqual(new[] { TlsVersion.Tls12 }, policy.DisabledVersions.ToArray());
        Assert.IsEmpty(policy.CipherSuites!);
        Assert.IsEmpty(policy.Groups!);
        Assert.IsEmpty(policy.SignatureAlgorithms!);
        CollectionAssert.AreEqual(new[] { @"Hashes\SHA" }, policy.DisabledAlgorithms.ToArray());
        Assert.IsTrue(policy.AllowsOnlyFipsGroups);
        Assert.AreEqual(int.MaxValue, policy.MinimumRsaKeyExchangeBits);
    }

    // The lowest-version setting is asked for once per version, and is still named once (BL-7618).
    [TestMethod]
    public void Read_ValuesThatMayNotBeRead_NamesEachOnceWithItsReason()
    {
        var policy = WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader()
            .With(WindowsTlsPolicy.DeviceManagementVersionKey, "OverrideMinimumEnabledTLSVersionClient", new SecurityException("not allowed"))
            .With(WindowsTlsPolicy.LocalKey, "Functions", new UnauthorizedAccessException("denied")));

        CollectionAssert.AreEquivalent(
            new[]
            {
                $@"HKEY_LOCAL_MACHINE\{WindowsTlsPolicy.DeviceManagementVersionKey}\OverrideMinimumEnabledTLSVersionClient: not allowed",
                $@"HKEY_LOCAL_MACHINE\{WindowsTlsPolicy.LocalKey}\Functions: denied",
            },
            policy.UnreadableSettings.ToArray());
    }

    // Only a refused read counts as a setting that allows nothing; a fault of the reader is not hidden.
    [TestMethod]
    public void Read_TheReaderFailsAnotherWay_ThrowsTheFailure() =>
        Assert.ThrowsExactly<InvalidOperationException>(() => WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader().With(Tls12Client, "Enabled", new InvalidOperationException("fault"))));

    [TestMethod]
    public void Read_ValuesThatCanBeRead_NamesNone() =>
        Assert.IsEmpty(WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader().With(Tls12Client, "Enabled", 0)).UnreadableSettings);

    [TestMethod]
    public void ForBuild_TheOpenSslBuild_AllowsEverything() =>
        Assert.AreSame(WindowsTlsPolicy.None, WindowsTlsPolicy.ForBuild(matchesSchannelBuild: false));

    // A DWORD of 2^31 and above reads as a negative number.
    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(2048, 2048)]
    [DataRow(-1, int.MaxValue)]
    [DataRow("2048", int.MaxValue)]
    public void Read_TheShortestRsaKey_IsTakenAndAnOddValueAllowsNone(object value, int bits) =>
        Assert.AreEqual(bits, WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader()
            .With(WindowsTlsPolicy.SchannelKey + @"\KeyExchangeAlgorithms\PKCS", "ClientMinKeyBitLength", value)).MinimumRsaKeyExchangeBits);

    // A provider made without the policy would offer what an administrator turned off.
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void PublicConstructors_OnWindows_CarryThisComputersPolicy()
    {
        var thisComputers = WindowsTlsPolicy.ForBuild(matchesSchannelBuild: true);

        Assert.AreNotSame(WindowsTlsPolicy.None, thisComputers);
        Assert.AreSame(thisComputers, new HandBuiltTlsProvider(new TlsClientOptions(), TimeProvider.System).WindowsPolicy);
        Assert.AreSame(thisComputers, new SslStreamTlsProvider(new TlsClientOptions()).WindowsPolicy);
    }
}
