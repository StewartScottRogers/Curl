using System.Security.Cryptography;
using Curl.Cryptography;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Composition;

namespace Curl.Extension.MlDsaCertificates.UnitTests;

[TestClass]
public sealed class MlDsaCertificatesExtensionTests
{
    [TestMethod]
    public void HookFor_TheOptionGiven_GivesTheHook()
    {
        Assert.IsInstanceOfType<MlDsaCertificateCheckHook>(MlDsaCertificatesExtension.HookFor(Given()));
    }

    [TestMethod]
    public void HookFor_TheOptionNotGiven_GivesNone()
    {
        Assert.IsNull(MlDsaCertificatesExtension.HookFor(ExtensionOptionValues.None));
        Assert.ThrowsExactly<ArgumentNullException>(() => MlDsaCertificatesExtension.HookFor(null!));
    }

    [TestMethod]
    public void Composition_RegistersTheOptionOnlyWhileExtensionsAreOn()
    {
        Assert.Contains(MlDsaCertificatesExtension.Option, ExtensionCommandLineOptions.For(_ => null, _ => false));
        Assert.DoesNotContain(MlDsaCertificatesExtension.Option, ExtensionCommandLineOptions.For(name => name == ExtensionSwitch.Variable ? "0" : null, _ => false));
        Assert.AreEqual(ExtensionOptionArgument.None, MlDsaCertificatesExtension.Option.Argument);
    }

    [TestMethod]
    public void Composition_ActivatesTheHookOnlyWhenTheOptionIsGiven()
    {
        Assert.IsTrue(CertificateCheckHooks.ActivatedBy(Given(), ExtensionCertificateCheckHookCatalogue.Entries).Hooks.OfType<MlDsaCertificateCheckHook>().Any());
        Assert.IsFalse(CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, ExtensionCertificateCheckHookCatalogue.Entries).Hooks.OfType<MlDsaCertificateCheckHook>().Any());
    }

    [TestMethod]
    public void Composition_ListsTheDescriptionInExtensionsAndAiHelp()
    {
        Assert.IsTrue(ExtensionListing.Lines(_ => null).Any(line => line.Contains("mldsa-verify", StringComparison.Ordinal)));
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), MlDsaCertificatesExtension.Description.Summary);
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), "--mldsa-verify");
    }

    [TestMethod]
    public async Task HookFor_TheTransfersCaCertificateFile_IsWhereALeftOutRootIsLookedUp()
    {
        using MlDsa key = TestCertificate.KeyPair(MlDsaParameterSet.MlDsa44, 9);
        byte[] leaf = new TestCertificate { Issuer = "root", PublicKey = TestCertificate.PublicKeyOf(key) }.SignedBy(key);
        byte[] root = new TestCertificate { Subject = "root", Issuer = "root", PublicKey = TestCertificate.PublicKeyOf(key) }.SignedBy(key);
        string file = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(file, new string(PemEncoding.Write("CERTIFICATE", root)));

            Assert.IsNull(await Refusal(new ExtensionTlsTrust(CaCertificateFile: file)));
            StringAssert.Contains(await Refusal(new ExtensionTlsTrust(Insecure: true, CaCertificateFile: file)), "nor a root the transfer trusts");
        }
        finally
        {
            File.Delete(file);
        }

        async Task<string?> Refusal(ExtensionTlsTrust trust) =>
            await MlDsaCertificatesExtension.HookFor(Given(trust))!.RefusalOfAsync([leaf], "example.com", 443, CancellationToken.None);
    }

    private static ExtensionOptionValues Given(ExtensionTlsTrust? trust = null) => new(new Dictionary<string, string> { [MlDsaCertificatesExtension.Option.Name] = string.Empty }, trust);
}
