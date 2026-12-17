using Curl.Extension.Composition;

namespace Curl.Extension.Ntlm.UnitTests;

[TestClass]
public sealed class NtlmExtensionTests
{
    [TestMethod]
    public void OptionNames_AreCurlsTwoNtlmOptions() =>
        CollectionAssert.AreEqual(new[] { "ntlm", "proxy-ntlm" }, NtlmExtension.OptionNames.ToArray());

    [TestMethod]
    public void Description_NamesTheExtensionAndAddsNoSchemeOrOption()
    {
        Assert.AreEqual("ntlm", NtlmExtension.Description.Name);
        Assert.IsEmpty(NtlmExtension.Description.Schemes);
        Assert.IsEmpty(NtlmExtension.Description.Options);
        StringAssert.Contains(NtlmExtension.Description.Summary, "--ntlm");
        StringAssert.Contains(NtlmExtension.Description.Summary, "--proxy-ntlm");
    }

    [TestMethod]
    public void Description_IsListedByExtendedHelp()
    {
        IReadOnlyList<string> lines = ExtensionListing.Lines(_ => null);

        Assert.IsTrue(lines.Any(line => line.StartsWith("ntlm:", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void Description_IsNotListedWhenExtensionsAreOff()
    {
        IReadOnlyList<string> lines = ExtensionListing.Lines(name => name == ExtensionSwitch.Variable ? "0" : null);

        CollectionAssert.AreEqual(new[] { ExtensionListing.OffLine }, lines.ToArray());
    }
}
