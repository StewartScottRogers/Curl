namespace Curl.Extension.HttpFile;

/// <summary>Checks the curl arguments <see cref="HttpFileRequest" /> gives for each method, header and body.</summary>
[TestClass]
public sealed class HttpFileRequestTests
{
    [TestMethod]
    public void Arguments_Head_UsesHeadNotX() =>
        CollectionAssert.AreEqual(new[] { "--head", "--globoff", "http://h/" }, Request("HEAD").Arguments().ToArray());

    [TestMethod]
    public void Arguments_GetWithABody_NamesTheMethod() =>
        CollectionAssert.AreEqual(new[] { "-X", "GET", "--globoff", "http://h/", "-H", "Content-Type:", "--data-raw", "@x" }, Request("GET", body: "@x").Arguments().ToArray());

    [TestMethod]
    public void Arguments_PostWithoutABody_NamesTheMethod() =>
        CollectionAssert.AreEqual(new[] { "-X", "POST", "--globoff", "http://h/" }, Request("POST").Arguments().ToArray());

    [TestMethod]
    public void Arguments_PostWithABodyFile_SendsTheFileAsIs() =>
        CollectionAssert.AreEqual(new[] { "--globoff", "http://h/", "-H", "Content-Type:", "--data-binary", "@body.bin" }, Request("POST", bodyFile: "body.bin").Arguments().ToArray());

    [TestMethod]
    public void Arguments_HeaderWithAnEmptyValue_IsSentEmptyWithASemicolon() =>
        CollectionAssert.AreEqual(
            new[] { "-H", "X-Empty;", "-H", "X-Full: 1" },
            new HttpFileRequest("GET", "http://h/", ["X-Empty :  ", "X-Full: 1"], null, null).Arguments().Skip(2).ToArray());

    [TestMethod]
    [DataRow("Content-Type: application/json")]
    [DataRow("content-type: text/plain")]
    [DataRow("Content-Type;")]
    public void Arguments_BodyThatDeclaresAContentType_KeepsItAndRemovesNothing(string header)
    {
        string[] arguments = new HttpFileRequest("PUT", "http://h/", [header], "x", null).Arguments().ToArray();

        Assert.AreEqual(1, arguments.Count(argument => argument.StartsWith("Content-Type", StringComparison.OrdinalIgnoreCase)));
        CollectionAssert.DoesNotContain(arguments, "Content-Type:");
    }

    [TestMethod]
    public void Arguments_BodyWithNoContentType_RemovesCurlsDefaultFormType() =>
        CollectionAssert.AreEqual(
            new[] { "-X", "PUT", "--globoff", "http://h/", "-H", "X-A: 1", "-H", "Content-Type:", "--data-raw", "line1\nline2" },
            new HttpFileRequest("PUT", "http://h/", ["X-A: 1"], "line1\nline2", null).Arguments().ToArray());

    [TestMethod]
    public void Arguments_NoBody_AddsNoContentTypeRemoval() =>
        CollectionAssert.DoesNotContain(Request("GET").Arguments().ToArray(), "Content-Type:");

    private static HttpFileRequest Request(string method, string? body = null, string? bodyFile = null) =>
        new(method, "http://h/", [], body, bodyFile);
}
