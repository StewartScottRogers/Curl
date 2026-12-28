namespace Curl.Protocol.Abstractions.UnitTests;

/// <summary>
/// Pins <see cref="CurlUrl.ToIdnHost" />: a name that is not ASCII is its Punycode, and one IDNA cannot convert is
/// none (BL-7406).
/// </summary>
[TestClass]
public sealed class CurlUrlToIdnHostTests
{
    [TestMethod]
    [DataRow("bücher.example", "xn--bcher-kva.example")]
    [DataRow("BÜCHER.example", "xn--bcher-kva.example")]
    [DataRow("Proxy.example", "Proxy.example")]
    [DataRow("::1", "::1")]
    [DataRow("b℀é.example", null)]
    public void ToIdnHost_Name_IsWhatCurlResolves(string name, string? expected) =>
        Assert.AreEqual(expected, CurlUrl.ToIdnHost(name));

    [TestMethod]
    public void ToIdnHost_Null_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => CurlUrl.ToIdnHost(null!));
}
