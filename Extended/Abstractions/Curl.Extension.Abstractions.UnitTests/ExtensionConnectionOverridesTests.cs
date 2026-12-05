namespace Curl.Extension.Abstractions;

[TestClass]
public sealed class ExtensionConnectionOverridesTests
{
    [TestMethod]
    public void None_HoldsNoEntryAndNoMapping()
    {
        Assert.IsEmpty(ExtensionConnectionOverrides.None.ResolveEntries);
        Assert.IsEmpty(ExtensionConnectionOverrides.None.ConnectToMappings);
    }

    [TestMethod]
    public void ConnectionOverrides_OfValuesWithNone_AreNone() =>
        Assert.AreSame(ExtensionConnectionOverrides.None, ExtensionOptionValues.None.ConnectionOverrides);

    [TestMethod]
    public void ConnectionOverrides_Given_AreKept()
    {
        ExtensionConnectionOverrides overrides = new(["a.test:443:127.0.0.1"], ["a.test:443:b.test:8443"]);

        ExtensionOptionValues values = new(new Dictionary<string, string>(), null, overrides);

        Assert.AreSame(overrides, values.ConnectionOverrides);
    }
}
