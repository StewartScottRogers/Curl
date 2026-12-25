using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>STD-583 (BL-7057): curl 8.24.0 percent-decodes the URL's login options.</summary>
[TestClass]
public sealed class FitnessStd583Tests
{
    [TestMethod]
    [DataRow("AUTH=%2A")]
    [DataRow("AUTH=%50LAIN")]
    public async Task ExecuteAsync_PercentEncodedUrlLoginOptions_AreDecoded(string options)
    {
        var context = new TransferContext { Url = CurlUrl.Parse("pop3://u;" + options + ":p@127.0.0.1:18110/"), Output = Stream.Null };
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("+OK POP3 ready\r\n"));

        var result = await new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider()).ExecuteAsync(context);

        Assert.AreNotEqual(CurlExitCode.UrlMalformat, result.ExitCode);
    }
}
