using Curl.Api.Codes;
using Curl.Api.EngineContracts.Mime;
using Curl.Api.Options.Http;
using Curl.Core.FileSystem;

namespace Curl.Engine;

[TestClass]
public sealed class FormAddCallNullFileNameTests
{
    [TestMethod]
    [DataRow(CurlFormOption.FileName)]
    [DataRow(CurlFormOption.Buffer)]
    public void Add_NullNameAsTheFirstName_AnswersNull(CurlFormOption option)
    {
        CurlFormAddCode code = NewForm().Add([new(CurlFormOption.CopyName, "a"), new(option, null)]);

        Assert.AreEqual(CurlFormAddCode.Null, code);
    }

    [TestMethod]
    [DataRow(CurlFormOption.FileName)]
    [DataRow(CurlFormOption.Buffer)]
    public void Add_NullNameAfterANameWasGiven_AnswersNullNotOptionTwice(CurlFormOption option)
    {
        CurlFormAddCode code = NewForm().Add([new(CurlFormOption.CopyName, "a"), new(CurlFormOption.FileName, "x.txt"), new(option, null)]);

        Assert.AreEqual(CurlFormAddCode.Null, code);
    }

    [TestMethod]
    public void Add_SecondNonNullName_StillAnswersOptionTwice()
    {
        CurlFormAddCode code = NewForm().Add([new(CurlFormOption.CopyName, "a"), new(CurlFormOption.FileName, "x.txt"), new(CurlFormOption.Buffer, "y")]);

        Assert.AreEqual(CurlFormAddCode.OptionTwice, code);
    }

    private static ManagedFormBuilder NewForm() => new(new PhysicalFileSystem(), () => "b0");
}
