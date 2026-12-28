using Curl.Extension.Abstractions.Arguments;

namespace Curl.Extension.OpenApi;

/// <summary>Checks the request built for an operation against OpenAPI 3.1 §4.8.8.1 (Patterned Fields: the path appended to the server URL), §4.8.12 (Parameter Object) and §4.8.13 (Request Body Object).</summary>
[TestClass]
public sealed class OpenApiRequestTests
{
    private static readonly OpenApiParameter Id = new("id", "path", "simple", false, true, false);
    private static readonly OpenApiParameter Page = new("page", "query", "form", true, false, false);
    private static readonly OpenApiRequestBody JsonBody = new("application/json", new Dictionary<string, OpenApiPropertyType>());

    [TestMethod]
    public void Arguments_ServerUrlWithATrailingSlash_IsJoinedToThePathWithOne() =>
        CollectionAssert.AreEqual(new[] { "http://h/v1/items/3" }, Arguments(Operation("get", "http://h/v1/", Id), null, ("id", "3")).ToArray());

    [TestMethod]
    public void Arguments_OptionalParameterLeftOut_IsNotSent_AndAQueryIsJoinedWithAmpersands()
    {
        OpenApiParameter sort = new("sort", "query", "form", true, false, false);

        CollectionAssert.AreEqual(new[] { "http://h/items/3" }, Arguments(Operation("get", "http://h", Id, Page), null, ("id", "3")).ToArray());
        CollectionAssert.AreEqual(new[] { "http://h/items/3?page=2&sort=a" }, Arguments(Operation("get", "http://h", Id, Page, sort), null, ("id", "3"), ("sort", "a"), ("page", "2")).ToArray());
    }

    [TestMethod]
    public void Arguments_RequiredParameterLeftOut_FailsWithExit2()
    {
        ArgumentExpansionException failure = Assert.ThrowsExactly<ArgumentExpansionException>(() => Arguments(Operation("get", "http://h", Id), null));

        Assert.AreEqual(CurlExitCode.FailedInit, failure.ExitCode);
        Assert.AreEqual("openapi: operation op needs parameter id", failure.Message);
    }

    // EXT-295: curl removes dot segments and an empty segment names the collection.
    [TestMethod]
    [DataRow("simple", "..")]
    [DataRow("simple", ".")]
    [DataRow("simple", "")]
    [DataRow("label", "")]
    [DataRow("label", ".")]
    [DataRow("matrix", "")]
    public void Arguments_PathValueThatWouldAddressAnotherResource_FailsWithExit2(string style, string value)
    {
        OpenApiParameter id = new("id", "path", style, false, true, false);

        ArgumentExpansionException failure = Assert.ThrowsExactly<ArgumentExpansionException>(() => Arguments(Operation("delete", "http://h", id), null, ("id", value)));

        Assert.AreEqual(CurlExitCode.FailedInit, failure.ExitCode);
        StringAssert.Contains(failure.Message, "would address another resource");
    }

    [TestMethod]
    public void Arguments_PathValueWithDotsThatIsNoDotSegment_IsSent() =>
        CollectionAssert.AreEqual(new[] { "-X", "DELETE", "http://h/items/..." }, Arguments(Operation("delete", "http://h", Id), null, ("id", "...")).ToArray());

    [TestMethod]
    public void Arguments_UrlWithGlobCharacters_TurnsGlobbingOff()
    {
        OpenApiParameter filter = new("f", "query", "form", true, false, true);

        CollectionAssert.AreEqual(new[] { "http://h/[a]/items/1?f=%7Bx%7D", "--globoff" }, Arguments(Operation("get", "http://h/[a]", Id, filter), null, ("id", "1"), ("f", "{x}")).ToArray());
    }

    [TestMethod]
    public void Arguments_ServerUrlStartingWithAGlobCharacter_TurnsGlobbingOff() =>
        CollectionAssert.AreEqual(new[] { "{scheme}://h/items/1", "--globoff" }, Arguments(Operation("get", "{scheme}://h", Id), null, ("id", "1")).ToArray());

    [TestMethod]
    public void Arguments_RelativeServerUrl_FailsAskingForOpenApiServer() =>
        Assert.AreEqual(
            "openapi: server URL /api is relative; give --openapi-server <url>",
            Assert.ThrowsExactly<ArgumentExpansionException>(() => Arguments(Operation("get", "/api", Id), null, ("id", "1"))).Message);

    [TestMethod]
    public void Arguments_RelativeServerUrlWithOpenApiServer_UsesIt() =>
        CollectionAssert.AreEqual(new[] { "https://x/items/1" }, Arguments(Operation("get", "/api", Id), "https://x", ("id", "1")).ToArray());

    [TestMethod]
    public void Arguments_ValueForNoParameterWithoutARequestBody_FailsWithExit2()
    {
        var failure = Assert.ThrowsExactly<ArgumentExpansionException>(() => Arguments(Operation("get", "http://h", Id), null, ("id", "1"), ("colour", "red")));
        Assert.AreEqual("openapi: operation op has no parameter or request body for colour", failure.Message);
        Assert.AreEqual(CurlExitCode.FailedInit, failure.ExitCode);
    }

    [TestMethod]
    [DataRow("get", false, new[] { "http://h/items/1" })]
    [DataRow("get", true, new[] { "-X", "GET", "http://h/items/1", "-H", "Content-Type: application/json", "--data-binary", """{"a":"b"}""" })]
    [DataRow("post", true, new[] { "http://h/items/1", "-H", "Content-Type: application/json", "--data-binary", """{"a":"b"}""" })]
    [DataRow("post", false, new[] { "-X", "POST", "http://h/items/1" })]
    [DataRow("put", true, new[] { "-X", "PUT", "http://h/items/1", "-H", "Content-Type: application/json", "--data-binary", """{"a":"b"}""" })]
    [DataRow("head", false, new[] { "-I", "http://h/items/1" })]
    public void Arguments_Method_IsLeftToCurlOnlyWhereItsDefaultMatches(string method, bool withBody, string[] expected)
    {
        OpenApiOperation operation = Operation(method, "http://h", Id) with { RequestBody = JsonBody };

        IReadOnlyList<string> arguments = withBody ? Arguments(operation, null, ("id", "1"), ("a", "b")) : Arguments(operation, null, ("id", "1"));

        CollectionAssert.AreEqual(expected, arguments.ToArray());
    }

    [TestMethod]
    public void Arguments_SeveralCookies_AreJoinedIntoOneCookieArgument()
    {
        OpenApiParameter a = new("a", "cookie", "form", true, false, false);
        OpenApiParameter b = new("b", "cookie", "form", true, false, false);

        CollectionAssert.AreEqual(new[] { "http://h/items/1", "-b", "a=1; b=2" }, Arguments(Operation("get", "http://h", Id, a, b), null, ("id", "1"), ("a", "1"), ("b", "2")).ToArray());
    }

    // EXT-339: a header or cookie goes as given, so what would end it is refused rather than sent.
    [TestMethod]
    [DataRow("header", "simple", "X-H", "v\r\nInjected: 1", "openapi: header parameter X-H cannot hold CR, LF or NUL")]
    [DataRow("header", "simple", "X-H", "v\nx", "openapi: header parameter X-H cannot hold CR, LF or NUL")]
    [DataRow("header", "simple", "X-H", "v\0x", "openapi: header parameter X-H cannot hold CR, LF or NUL")]
    [DataRow("header", "simple", "X\r\nY", "v", "openapi: header parameter X\r\nY cannot hold CR, LF or NUL")]
    [DataRow("cookie", "form", "c", "a; admin=1", "openapi: cookie parameter c cannot hold \";\", CR, LF or NUL")]
    [DataRow("cookie", "form", "c", "a\r\nX: 1", "openapi: cookie parameter c cannot hold \";\", CR, LF or NUL")]
    [DataRow("cookie", "form", "c;d", "a", "openapi: cookie parameter c;d cannot hold \";\", CR, LF or NUL")]
    public void Arguments_HeaderOrCookieHoldingItsDelimiter_FailsWithExit2(string location, string style, string name, string value, string message)
    {
        OpenApiParameter parameter = new(name, location, style, false, false, false);

        ArgumentExpansionException failure = Assert.ThrowsExactly<ArgumentExpansionException>(() => Arguments(Operation("get", "http://h", Id, parameter), null, ("id", "1"), (name, value)));

        Assert.AreEqual(CurlExitCode.FailedInit, failure.ExitCode);
        Assert.AreEqual(message, failure.Message);
    }

    [TestMethod]
    [DataRow("", "X-H;")]
    [DataRow(" \t", "X-H;")]
    [DataRow("a;b, c", "X-H: a;b, c")]
    public void Arguments_HeaderValue_IsSentEvenWhenBlank(string value, string header)
    {
        OpenApiParameter parameter = new("X-H", "header", "simple", false, false, false);

        CollectionAssert.AreEqual(new[] { "http://h/items/1", "-H", header }, Arguments(Operation("get", "http://h", Id, parameter), null, ("id", "1"), ("X-H", value)).ToArray());
    }

    [TestMethod]
    public void Arguments_AllowReservedValue_CannotEndTheQueryOrAddAParameter()
    {
        OpenApiParameter query = new("q", "query", "form", true, false, true);

        CollectionAssert.AreEqual(new[] { "http://h/items/1?q=a/b%26admin%3D1%2B%23%5B%5D" }, Arguments(Operation("get", "http://h", Id, query), null, ("id", "1"), ("q", "a/b&admin=1+#[]")).ToArray());
    }

    [TestMethod]
    public void Arguments_RequiredBodyGivenNowhere_FailsWithExit2()
    {
        OpenApiOperation operation = Operation("post", "http://h", Id) with { RequestBody = JsonBody with { Required = true } };

        ArgumentExpansionException failure = Assert.ThrowsExactly<ArgumentExpansionException>(() => OpenApiRequest.Arguments(operation, null, Named(("id", "1")), ["-sS", "--silent", "-", "x", "-o", "out"]));

        Assert.AreEqual(CurlExitCode.FailedInit, failure.ExitCode);
        Assert.AreEqual("openapi: operation op needs a request body; give its properties as name=value", failure.Message);
    }

    [TestMethod]
    [DataRow("-d")]
    [DataRow("-sd{}")]
    [DataRow("-F")]
    [DataRow("-T")]
    [DataRow("-K")]
    [DataRow("--data-binary")]
    [DataRow("--json")]
    [DataRow("--form-string")]
    [DataRow("--upload-file")]
    [DataRow("--config")]
    [DataRow("--expand-data")]
    public void Arguments_RequiredBodyThatAnotherArgumentMayGive_IsLeftToCurl(string option)
    {
        OpenApiOperation operation = Operation("post", "http://h", Id) with { RequestBody = JsonBody with { Required = true } };

        CollectionAssert.AreEqual(new[] { "-X", "POST", "http://h/items/1" }, OpenApiRequest.Arguments(operation, null, Named(("id", "1")), [option]).ToArray());
    }

    private static OpenApiOperation Operation(string method, string serverUrl, params OpenApiParameter[] parameters) =>
        new("op", method, "/items/{id}", serverUrl, parameters, null);

    private static IReadOnlyList<string> Arguments(OpenApiOperation operation, string? serverUrl, params (string Name, string Value)[] values) =>
        OpenApiRequest.Arguments(operation, serverUrl, Named(values), []);

    private static OrderedDictionary<string, List<string>> Named(params (string Name, string Value)[] values)
    {
        OrderedDictionary<string, List<string>> named = new(StringComparer.Ordinal);
        foreach ((string name, string value) in values)
        {
            if (!named.TryGetValue(name, out List<string>? list))
            {
                list = [];
                named.Add(name, list);
            }

            list.Add(value);
        }

        return named;
    }
}
