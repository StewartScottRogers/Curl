using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Composition;

namespace Curl.Extension.Sigstore.UnitTests;

[TestClass]
public sealed class SigstoreExtensionTests
{
    [TestMethod]
    public void HookFor_TheBundleGiven_GivesTheHookWithEveryValue()
    {
        var hook = (SigstoreTransferHook)SigstoreExtension.HookFor(Given(
            ("sigstore-bundle", "a.sigstore.json"), ("sigstore-identity", "me@example.com"), ("sigstore-issuer", "https://issuer"), ("sigstore-root", "fulcio.pem"), ("sigstore-trusted-root", "trusted_root.json")))!;
        var withKey = (SigstoreTransferHook)SigstoreExtension.HookFor(Given(("sigstore-bundle", "a.sigstore.json"), ("sigstore-key", "key.pub"), ("sigstore-trusted-root", "trusted_root.json")))!;

        Assert.AreEqual(new SigstoreExpectation("a.sigstore.json", "me@example.com", "https://issuer", "fulcio.pem", "trusted_root.json"), hook.Expectation);
        Assert.AreEqual(new SigstoreExpectation("a.sigstore.json", null, null, null, "trusted_root.json", "key.pub"), withKey.Expectation);
    }

    [TestMethod]
    public void HookFor_NoSigstoreOptionGiven_GivesNone()
    {
        Assert.IsNull(SigstoreExtension.HookFor(ExtensionOptionValues.None));
        Assert.ThrowsExactly<ArgumentNullException>(() => SigstoreExtension.HookFor(null!));
    }

    [TestMethod]
    public void Composition_RegistersTheOptionsOnlyWhileExtensionsAreOn()
    {
        var on = ExtensionCommandLineOptions.For(_ => null, _ => false);
        var off = ExtensionCommandLineOptions.For(name => name == ExtensionSwitch.Variable ? "0" : null, _ => false);

        foreach (var option in new[] { SigstoreExtension.BundleOption, SigstoreExtension.IdentityOption, SigstoreExtension.IssuerOption, SigstoreExtension.KeyOption, SigstoreExtension.RootOption, SigstoreExtension.TrustedRootOption })
        {
            Assert.Contains(option, on);
            Assert.DoesNotContain(option, off);
        }
    }

    [TestMethod]
    public void Composition_ActivatesTheHookOnlyWhenASigstoreOptionIsGiven()
    {
        Assert.IsTrue(TransferHooks.ActivatedBy(Given(("sigstore-bundle", "a.sigstore.json"), ("sigstore-identity", "me"), ("sigstore-root", "r.pem")), ExtensionTransferHookCatalogue.Entries).Hooks.OfType<SigstoreTransferHook>().Any());
        Assert.IsTrue(TransferHooks.ActivatedBy(Given(("sigstore-bundle", "a.sigstore.json"), ("sigstore-identity", "me"), ("sigstore-root", "r.pem")), ExtensionTransferHookCatalogue.Entries).Hooks.OfType<SigstoreTransferHook>().Any());
        Assert.IsFalse(TransferHooks.ActivatedBy(ExtensionOptionValues.None, ExtensionTransferHookCatalogue.Entries).Hooks.OfType<SigstoreTransferHook>().Any());
    }

    [TestMethod]
    [DataRow("sigstore-identity", "me", "--sigstore-identity")]
    [DataRow("sigstore-root", "r.pem", "--sigstore-root")]
    [DataRow("sigstore-trusted-root", "trusted_root.json", "--sigstore-trusted-root")]
    [DataRow("sigstore-issuer", "https://issuer", "--sigstore-issuer")]
    [DataRow("sigstore-key", "key.pub", "--sigstore-key")]
    public void HookFor_ACompanionWithoutTheBundle_IsRefusedAtActivationNamingTheBundle(string name, string value, string named)
    {
        ArgumentException error = Assert.ThrowsExactly<ArgumentException>(() => SigstoreExtension.HookFor(Given((name, value))));

        Assert.AreEqual(named + " needs --sigstore-bundle", error.Message.Replace(" (Parameter 'values')", string.Empty, StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow("sigstore-root", "r.pem")]
    [DataRow("sigstore-trusted-root", "trusted_root.json")]
    [DataRow("sigstore-identity", "me")]
    public void HookFor_BundleWithoutIdentityOrRoot_IsRefusedAtActivationWithoutParameterText(string name, string value)
    {
        ArgumentException error = Assert.ThrowsExactly<ArgumentException>(() => SigstoreExtension.HookFor(Given(("sigstore-bundle", "x.json"), (name, value))));

        Assert.AreEqual("--sigstore-bundle needs --sigstore-identity, and --sigstore-root or --sigstore-trusted-root; or --sigstore-key", error.Message);
    }

    [TestMethod]
    [DataRow("sigstore-identity", "me")]
    [DataRow("sigstore-issuer", "https://issuer")]
    [DataRow("sigstore-root", "r.pem")]
    public void HookFor_AKeyWithWhatIsForACertificate_IsRefusedAtActivation(string name, string value)
    {
        ArgumentException error = Assert.ThrowsExactly<ArgumentException>(() => SigstoreExtension.HookFor(Given(("sigstore-bundle", "x.json"), ("sigstore-key", "key.pub"), (name, value))));

        Assert.AreEqual("--sigstore-key cannot be used with --sigstore-identity, --sigstore-issuer or --sigstore-root, which are for a bundle with a certificate", error.Message);
    }

    [TestMethod]
    public void Composition_ListsTheDescriptionInExtensionsAndAiHelp()
    {
        Assert.IsTrue(ExtensionListing.Lines(_ => null).Any(line => line.Contains("sigstore", StringComparison.Ordinal)));
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), SigstoreExtension.Description.Summary);
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), "a Merkle inclusion proof that leads to the root hash of a checkpoint signed by a trusted log");
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), "a signed certificate timestamp by a trusted certificate transparency log");
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), "every RFC 3161 timestamp must verify when the trusted root lists a timestamp authority");
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), "a DSSE envelope whose in-toto statement names the download's digest");
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), "Without --sigstore-key such a bundle is refused.");
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), "PEM file of the public key that must have signed the bundle");
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), "--sigstore-identity");
        StringAssert.Contains(ExtensionListing.Markdown(_ => null), "--sigstore-trusted-root");
    }

    private static ExtensionOptionValues Given(params (string Name, string Value)[] options) =>
        new(options.ToDictionary(option => option.Name, option => option.Value));
}
