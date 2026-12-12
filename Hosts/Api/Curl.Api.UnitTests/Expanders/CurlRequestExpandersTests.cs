using System.Text;
using Curl.Api.Codes;
using Curl.Api.Errors;
using Curl.Cli;

namespace Curl.Api.Expanders;

// CurlRequest.FromOpenApi and CurlRequest.FromHttpFile (BL-6734, ADR-1626): the descriptions and .http files are real
// files in a temporary directory the test creates and deletes; nothing is sent.
[TestClass]
public sealed class CurlRequestExpandersTests
{
    private const string PetStore = """
        {
          "openapi": "3.1.0",
          "info": { "title": "Pet store", "version": "1" },
          "servers": [ { "url": "https://pets.example/v2" } ],
          "paths": {
            "/pets/{petId}": {
              "get": {
                "operationId": "getPet",
                "parameters": [
                  { "name": "petId", "in": "path", "required": true },
                  { "name": "fields", "in": "query" },
                  { "name": "X-Trace", "in": "header" },
                  { "name": "session", "in": "cookie" }
                ]
              },
              "delete": { "operationId": "deletePet", "parameters": [ { "name": "petId", "in": "path", "required": true } ] },
              "head": { "operationId": "petExists", "parameters": [ { "name": "petId", "in": "path", "required": true } ] }
            },
            "/pets": {
              "post": {
                "operationId": "addPet",
                "requestBody": { "content": { "application/json": { "schema": { "type": "object", "properties": { "name": { "type": "string" } } } } } }
              }
            },
            "/photos": {
              "post": {
                "operationId": "addPhoto",
                "requestBody": { "content": { "multipart/form-data": { "schema": { "type": "object", "properties": { "caption": { "type": "string" } } } } } }
              }
            }
          }
        }
        """;

    private string directory = string.Empty;

    [TestInitialize]
    public void CreateDirectory()
    {
        directory = Directory.CreateTempSubdirectory("curl-api-expanders-").FullName;
    }

    [TestCleanup]
    public void DeleteDirectory()
    {
        Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public void FromOpenApi_GetWithPathQueryHeaderAndCookie_BuildsWhatTheConsoleSends()
    {
        CurlRequest request = CurlRequest.FromOpenApi(Write("pets.json", PetStore), "getPet", parameters: [new("petId", "7"), new("fields", "name"), new("X-Trace", "abc"), new("session", "s1")]);

        Assert.AreEqual(HttpMethod.Get, request.Method);
        Assert.AreEqual("https://pets.example/v2/pets/7?fields=name", request.Url);
        CollectionAssert.AreEqual(new[] { new KeyValuePair<string, string>("X-Trace", "abc") }, request.Headers.ToArray());
        Assert.AreEqual("session=s1", request.Http!.Cookie);
        Assert.IsNull(request.Body);
    }

    [TestMethod]
    public void FromOpenApi_ServerGiven_ReplacesTheDescriptionsServer()
    {
        CurlRequest request = CurlRequest.FromOpenApi(Write("pets.json", PetStore), "deletePet", "http://localhost:8080", [new("petId", "7")]);

        Assert.AreEqual(new HttpMethod("DELETE"), request.Method);
        Assert.AreEqual("http://localhost:8080/pets/7", request.Url);
        Assert.IsNull(request.Http);
    }

    [TestMethod]
    public void FromOpenApi_HeadOperation_IsAHeadRequest()
    {
        CurlRequest request = CurlRequest.FromOpenApi(Write("pets.json", PetStore), "petExists", parameters: [new("petId", "7")]);

        Assert.AreEqual(HttpMethod.Head, request.Method);
    }

    [TestMethod]
    public void FromOpenApi_JsonBody_IsAPostWithTheTypedJson()
    {
        CurlRequest request = CurlRequest.FromOpenApi(Write("pets.json", PetStore), "addPet", parameters: [new("name", "Rex")]);

        Assert.AreEqual(HttpMethod.Post, request.Method);
        CollectionAssert.AreEqual(new[] { new KeyValuePair<string, string>("Content-Type", "application/json") }, request.Headers.ToArray());
        Assert.AreEqual("""{"name":"Rex"}""", BodyText(request));
    }

    [TestMethod]
    public void FromOpenApi_MultipartBody_IsAMultipartPost()
    {
        CurlRequest request = CurlRequest.FromOpenApi(Write("pets.json", PetStore), "addPhoto", parameters: [new("caption", "Sunset")]);

        Assert.AreEqual(HttpMethod.Post, request.Method);
        CurlMimePart part = ((CurlMultipartContent)request.Body!).Parts.Single();
        Assert.AreEqual("caption", part.Name);
    }

    [TestMethod]
    public void FromOpenApi_UnknownOperation_ThrowsTheConsolesRefusal()
    {
        CurlException failure = Assert.ThrowsExactly<CurlException>(() => CurlRequest.FromOpenApi(Write("pets.json", PetStore), "noSuchOperation"));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        StringAssert.StartsWith(failure.Message, "openapi: ");
    }

    [TestMethod]
    public void FromOpenApi_MissingRequiredParameter_Throws()
    {
        CurlException failure = Assert.ThrowsExactly<CurlException>(() => CurlRequest.FromOpenApi(Write("pets.json", PetStore), "getPet"));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        Assert.AreEqual("openapi: operation getPet needs parameter petId", failure.Message);
    }

    [TestMethod]
    public void FromOpenApi_DescriptionThatCannotBeRead_Throws()
    {
        CurlException failure = Assert.ThrowsExactly<CurlException>(() => CurlRequest.FromOpenApi(Path.Combine(directory, "missing.json"), "getPet"));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        StringAssert.StartsWith(failure.Message, "--openapi cannot read ");
    }

    [TestMethod]
    public void FromOpenApi_ExtensionsOff_RefusesTheOptionAsTheConsoleDoes()
    {
        CurlException failure = Assert.ThrowsExactly<CurlException>(() =>
            ExpandedCommandLineRequests.FromOpenApi("pets.json", "getPet", null, [], name => name == "CURL_EXTENSIONS" ? "0" : null, ExpandedCommandLineRequests.DiskReader));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        Assert.AreEqual("option --openapi: is unknown", failure.Message);
    }

    [TestMethod]
    public void FromOpenApi_NullArguments_Throw()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => CurlRequest.FromOpenApi(null!, "getPet"));
        Assert.ThrowsExactly<ArgumentNullException>(() => CurlRequest.FromOpenApi("pets.json", null!));
    }

    [TestMethod]
    public void FromHttpFile_SeveralRequests_AreReturnedInFileOrder()
    {
        string path = Write("items.http", """
            @host = localhost:8080

            GET http://{{host}}/api/items
            Accept: application/json
            X-Empty:

            ###

            POST http://{{host}}/api/items
            Content-Type: application/json

            {"name":"widget"}

            ###

            PUT http://{{host}}/api/items/1

            raw body
            """);

        IReadOnlyList<CurlRequest> requests = CurlRequest.FromHttpFile(path);

        Assert.AreEqual(3, requests.Count);
        Assert.AreEqual(HttpMethod.Get, requests[0].Method);
        Assert.AreEqual("http://localhost:8080/api/items", requests[0].Url);
        CollectionAssert.AreEqual(new[] { new KeyValuePair<string, string>("Accept", "application/json") }, requests[0].Headers.ToArray());
        CollectionAssert.AreEqual(new[] { "X-Empty" }, requests[0].EmptyHeaders.ToArray());
        Assert.AreEqual(HttpMethod.Post, requests[1].Method);
        Assert.AreEqual("""{"name":"widget"}""", BodyText(requests[1]));
        Assert.AreEqual(new HttpMethod("PUT"), requests[2].Method);
        CollectionAssert.AreEqual(new[] { "Content-Type" }, requests[2].RemovedHeaders.ToArray());
    }

    [TestMethod]
    public void FromHttpFile_NamedEnvironment_UsesItsVariables()
    {
        string path = Write("api.http", "GET https://{{hostname}}/ping");
        Write("http-client.env.json", """{ "dev": { "hostname": "dev.example" } }""");

        CurlRequest request = CurlRequest.FromHttpFile(path, "dev").Single();

        Assert.AreEqual("https://dev.example/ping", request.Url);
    }

    [TestMethod]
    public void FromHttpFile_HeadRequest_IsAHeadRequest()
    {
        CurlRequest request = CurlRequest.FromHttpFile(Write("head.http", "HEAD https://h.example/")).Single();

        Assert.AreEqual(HttpMethod.Head, request.Method);
    }

    [TestMethod]
    public void FromHttpFile_BodyFile_IsReadAsTheConsoleReadsIt()
    {
        string body = Write("body.json", """{"a":1}""");
        string path = Write("post.http", $"POST https://h.example/\nContent-Type: application/json\n\n< {body.Replace('\\', '/')}");

        CurlRequest request = CurlRequest.FromHttpFile(path).Single();

        Assert.AreEqual("""{"a":1}""", BodyText(request));
    }

    [TestMethod]
    public void FromHttpFile_BodyFileThatCannotBeRead_ThrowsReadError()
    {
        string path = Write("post.http", $"POST https://h.example/\nContent-Type: application/json\n\n< {directory.Replace('\\', '/')}/missing.json");

        CurlException failure = Assert.ThrowsExactly<CurlException>(() => CurlRequest.FromHttpFile(path));

        Assert.AreEqual(CurlCode.ReadError, failure.Code);
    }

    [TestMethod]
    public void FromHttpFile_BodyFileOfALaterRequestThatCannotBeRead_Throws()
    {
        string path = Write("two.http", $"GET https://h.example/\n\n###\n\nPOST https://h.example/\nContent-Type: text/plain\n\n< {directory.Replace('\\', '/')}/missing.txt");

        CurlException failure = Assert.ThrowsExactly<CurlException>(() => CurlRequest.FromHttpFile(path));

        Assert.AreEqual(CurlCode.ReadError, failure.Code);
    }

    [TestMethod]
    public void FromHttpFile_FileWithNoRequest_Throws()
    {
        CurlException failure = Assert.ThrowsExactly<CurlException>(() => CurlRequest.FromHttpFile(Write("empty.http", "# nothing here\n")));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        StringAssert.StartsWith(failure.Message, "http-file: no request in ");
    }

    [TestMethod]
    public void FromHttpFile_FileThatCannotBeRead_Throws()
    {
        CurlException failure = Assert.ThrowsExactly<CurlException>(() => CurlRequest.FromHttpFile(Path.Combine(directory, "missing.http")));

        Assert.AreEqual(CurlCode.FailedInit, failure.Code);
        StringAssert.StartsWith(failure.Message, "--http-file cannot read ");
    }

    [TestMethod]
    public void FromHttpFile_NullPath_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => CurlRequest.FromHttpFile(null!));
    }

    private string Write(string name, string text)
    {
        string path = Path.Combine(directory, name);
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return path;
    }

    private static string BodyText(CurlRequest request) =>
        Encoding.UTF8.GetString(((BytesContent)request.Body!).Bytes.Span);
}
