namespace Curl.Extension.Composition.UnitTests;

[TestClass]
public sealed class ExtensionSwitchTests
{
    [TestMethod]
    public void AreOn_VariableUnset_IsTrue() =>
        Assert.IsTrue(ExtensionSwitch.AreOn(_ => null));

    [TestMethod]
    public void AreOn_VariableZero_IsFalse() =>
        Assert.IsFalse(ExtensionSwitch.AreOn(name => name == ExtensionSwitch.Variable ? "0" : null));

    [TestMethod]
    [DataRow("1")]
    [DataRow("")]
    [DataRow("off")]
    public void AreOn_VariableAnythingButZero_IsTrue(string value) =>
        Assert.IsTrue(ExtensionSwitch.AreOn(name => name == ExtensionSwitch.Variable ? value : null));

    [TestMethod]
    public void AreOn_WithoutAReader_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => ExtensionSwitch.AreOn(null!));
}
