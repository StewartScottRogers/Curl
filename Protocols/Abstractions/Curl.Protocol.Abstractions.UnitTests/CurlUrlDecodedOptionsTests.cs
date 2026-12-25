namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="CurlUrl.DecodedOptions" /> (STD-583, BL-7057).</summary>
[TestClass]
public sealed class CurlUrlDecodedOptionsTests
{
    [TestMethod]
    [DataRow("imap://u;AUTH=%2A@h/", "AUTH=*")]
    [DataRow("pop3://u;AUTH=%zz@h/", "AUTH=%zz")]
    [DataRow("smtp://u:p@h/", null)]
    public void DecodedOptions_IsTheUrlsOptionsPercentDecoded(string url, string? expected)
    {
        Assert.AreEqual(expected, CurlUrl.Parse(url).DecodedOptions);
    }
}
