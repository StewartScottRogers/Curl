using System.Text;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins <see cref="CredentialEncoding" />: UTF-8 that keeps every byte, on every platform, since Windows'
/// own curl is a Unicode build (ADR-0022, ADR-1542; measured on <c>C:\Windows\System32\curl.exe</c> 8.23.0,
/// <c>-u é:日</c> sends <c>Basic w6k65pel</c>).
/// </summary>
[TestClass]
public sealed class CredentialEncodingTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void CommandLineText_IsUtf8()
    {
        var diagnostics = TestDiagnostics.For(TestContext);

        Encoding encoding = CredentialEncoding.CommandLineText;

        diagnostics.Act("code page", encoding.CodePage);
        diagnostics.Assert("code page", Encoding.UTF8.CodePage, encoding.CodePage);
        Assert.AreEqual(Encoding.UTF8.CodePage, encoding.CodePage);
    }

    [TestMethod]
    public void CommandLineText_NonAsciiCredentials_GoOutAsTheirUtf8Bytes()
    {
        byte[] bytes = CredentialEncoding.CommandLineText.GetBytes("é:日");

        Assert.AreEqual("w6k65pel", Convert.ToBase64String(bytes));
    }
}
