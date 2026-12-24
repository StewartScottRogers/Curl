using Curl.Extension.Abstractions;

namespace Curl.Extension.Composition;

[TestClass]
public sealed class ExtensionHookCataloguesTests
{
    private static readonly ExtensionOptionValues NoOptions = new(new Dictionary<string, string>());

    [TestMethod]
    public void SchemeHooks_WithNoOptionGiven_NoneActivates() =>
        Assert.IsTrue(ExtensionSchemeHookCatalogue.Entries.All(activator => activator(NoOptions) is null));

    [TestMethod]
    public void ResolverHooks_WithNoOptionGiven_NoneActivates() =>
        Assert.IsTrue(ExtensionResolverHookCatalogue.Entries.All(activator => activator(NoOptions) is null));

    [TestMethod]
    public void CertificateCheckHooks_WithNoOptionGiven_NoneActivates() =>
        Assert.IsTrue(ExtensionCertificateCheckHookCatalogue.Entries.All(activator => activator(NoOptions) is null));
}
