using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>STD-583 (BL-7057): curl 8.24.0 percent-decodes the URL's login options.</summary>
[TestClass]
public sealed class FitnessStd583Tests
{
    [TestMethod]
    [DataRow("AUTH=%2A")]
    [DataRow("AUTH=%50LAIN")]
    public async Task ExecuteAsync_PercentEncodedUrlLoginOptions_AreDecoded(string options)
    {
        var context = new TransferContext { Url = CurlUrl.Parse("smtp://u;" + options + ":p@127.0.0.1:18025/client.example"), Output = Stream.Null };

        var run = await SmtpRun.ExecuteAsync(context, new ScriptedConnection(Encoding.Latin1.GetBytes("220 localhost ESMTP\r\n")));

        Assert.AreNotEqual(CurlExitCode.UrlMalformat, run.Result.ExitCode);
        StringAssert.StartsWith(run.Sent, "EHLO ");
    }
}
