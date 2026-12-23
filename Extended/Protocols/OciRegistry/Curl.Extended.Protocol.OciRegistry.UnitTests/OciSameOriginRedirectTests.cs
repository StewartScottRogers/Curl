using System.Net;
using System.Security.Cryptography;
using System.Text;
using Curl.Extended.Protocol.OciRegistry.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.OciRegistry;

/// <summary>EXT-258 (BL-7036): a registry that redirects to itself gets its token again; another origin does not.</summary>
[TestClass]
public sealed class OciSameOriginRedirectTests
{
    private const string Challenge = "401 Unauthorized\r\nWWW-Authenticate: Bearer realm=\"https://auth.example/token\"";

    [TestMethod]
    [DataRow("/v2/elsewhere", true)]
    [DataRow("https://reg.example/v2/elsewhere", true)]
    [DataRow("https://REG.example:443/v2/elsewhere", true)]
    [DataRow("https://reg.example:8443/v2/elsewhere", false)]
    [DataRow("https://storage.example/v2/elsewhere", false)]
    [DataRow("http://reg.example/v2/elsewhere", false)]
    public async Task ExecuteAsync_RedirectAfterTheToken_SendsItOnlyToTheSameOrigin(string location, bool sent)
    {
        var connector = new SequenceConnector(
            SequenceConnector.Respond(Challenge),
            SequenceConnector.Respond("200 OK", """{"token":"t0k"}"""),
            SequenceConnector.Respond("307 Temporary Redirect\r\nLocation: " + location),
            SequenceConnector.Respond("200 OK", "blob"));
        string digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("blob")));
        var output = new MemoryStream();

        TransferResult result = await new OciRegistryProtocolHandler(connector).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("oci://reg.example/name@" + digest),
            Output = output,
            Credentials = new NetworkCredential("u", "p"),
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("blob", Encoding.UTF8.GetString(output.ToArray()));
        Assert.AreEqual(sent, connector[3].Written.Contains("Authorization: Bearer t0k\r\n", StringComparison.Ordinal));
        Assert.AreEqual(sent, connector[3].Written.Contains("Authorization:", StringComparison.Ordinal));
    }
}
