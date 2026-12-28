using Curl.Api.Options.Http;

namespace Curl.Console.UnitTests;

[TestClass]
public sealed class EasyOptionsFromCommandLineNonUtf8FormTests
{
    [TestMethod]
    [DataRow("-F")]
    [DataRow("--form-string")]
    public void EasyOptionsOf_AFormTextHoldingANonUtf8Byte_KeepsTheByte_Std631(string option)
    {
        var options = Curl.Cli.CommandLineParser.Parse([option, "n=a\uDCE9", "http://h/"], _ => true).Options!;

        var data = (EasyMimeBytes)EasyOptionsFromCommandLine.EasyOptionsOf(options, "http://h/").Http.MimePost!.Parts[0].Data!;

        CollectionAssert.AreEqual(new byte[] { (byte)'a', 0xE9 }, data.Bytes.ToArray());
    }
}
