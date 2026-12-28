using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>Pins which logins the auth schemes leave POP3 (curl 8.24.0, BL-7465).</summary>
[TestClass]
public sealed class Pop3LoginOptionsAuthSchemeTests
{
    [TestMethod]
    [DataRow(null, HttpAuthSchemes.Basic, true)]
    [DataRow(null, HttpAuthSchemes.Digest, false)]
    [DataRow(null, HttpAuthSchemes.None, false)]
    [DataRow("AUTH=*", HttpAuthSchemes.Digest, true)]
    public void Read_UnderAuthSchemes_LeavesUserAndPassOnlyWhereCurlDoes(string? options, HttpAuthSchemes schemes, bool anyMethod)
    {
        Pop3LoginOptions read = Pop3LoginOptions.Read(options, schemes)!;

        Assert.AreEqual(anyMethod, read.Method == Pop3LoginMethod.Any);
    }
}
