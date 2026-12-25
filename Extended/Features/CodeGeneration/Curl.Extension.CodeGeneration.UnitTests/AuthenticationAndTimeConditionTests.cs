using System.Net;

namespace Curl.Extension.CodeGeneration.UnitTests;

// BL-7249 (ADR-1876): generated code carries -z, and never sends a credential curl would not send.
[TestClass]
public sealed class AuthenticationAndTimeConditionTests
{
    private static readonly DateTimeOffset Date = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [TestMethod]
    [DataRow(TimeConditionKind.IfModifiedSince, "If-Modified-Since")]
    [DataRow(TimeConditionKind.IfUnmodifiedSince, "If-Unmodified-Since")]
    public void From_ATimeCondition_SendsCurlsHeaderAndSaysTheBodyIsNotChecked(TimeConditionKind kind, string name)
    {
        var request = GeneratedRequest.From(Context(new HttpRequestOptions(), null, new TimeCondition(Date, kind)));

        Assert.AreEqual("Fri, 02 Jan 2026 03:04:05 GMT", request.Headers.Single(header => header.Key == name).Value);
        StringAssert.Contains(request.Omissions.Single(), "-z");
    }

    [TestMethod]
    public void From_ATimeConditionHeaderGivenWithH_IsNotAddedAgain()
    {
        var http = new HttpRequestOptions { Headers = ["If-Modified-Since: mine"] };

        var request = GeneratedRequest.From(Context(http, null, new TimeCondition(Date, TimeConditionKind.IfModifiedSince)));

        Assert.AreEqual("mine", request.Headers.Single(header => header.Key == "If-Modified-Since").Value);
    }

    [TestMethod]
    [DataRow(HttpAuthSchemes.Digest)]
    [DataRow(HttpAuthSchemes.Ntlm)]
    [DataRow(HttpAuthSchemes.Negotiate)]
    [DataRow(HttpAuthSchemes.Any)]
    [DataRow(HttpAuthSchemes.Basic | HttpAuthSchemes.Digest)]
    public void For_CredentialsCurlDoesNotSendAsBasic_SendsNoAuthorizationAndSaysSo(HttpAuthSchemes schemes)
    {
        var request = GeneratedRequest.From(Context(new HttpRequestOptions { AuthSchemes = schemes }, new("u", "p")));

        AssertLeftOut(request, "answering the server's challenge");
    }

    [TestMethod]
    [DataRow(HttpAuthSchemes.Digest)]
    [DataRow(HttpAuthSchemes.Ntlm)]
    [DataRow(HttpAuthSchemes.Negotiate)]
    public void For_AChallengeSchemeWithoutCredentials_SaysSo(HttpAuthSchemes schemes)
    {
        var request = GeneratedRequest.From(Context(new HttpRequestOptions { AuthSchemes = schemes }));

        AssertLeftOut(request, "answering the server's challenge");
    }

    [TestMethod]
    public void For_ABearerTokenHeldForAChallenge_SendsNoAuthorizationAndSaysSo()
    {
        var http = new HttpRequestOptions { BearerToken = "tok", AuthSchemes = HttpAuthSchemes.Any | HttpAuthSchemes.Bearer };

        AssertLeftOut(GeneratedRequest.From(Context(http)), "answering the server's challenge");
    }

    [TestMethod]
    public void From_ABearerTokenCurlSendsAtOnce_SendsIt()
    {
        var http = new HttpRequestOptions { BearerToken = "tok", AuthSchemes = HttpAuthSchemes.Bearer };

        var request = GeneratedRequest.From(Context(http));

        Assert.AreEqual("Bearer tok", request.Headers.Single(header => header.Key == "Authorization").Value);
        Assert.IsEmpty(request.Omissions);
    }

    [TestMethod]
    public void For_AnAwsSigV4Signature_SendsNoBasicAndSaysSo()
    {
        var request = GeneratedRequest.From(Context(new HttpRequestOptions { AwsSigV4 = "aws:amz" }, new("u", "p")));

        AssertLeftOut(request, "--aws-sigv4");
    }

    [TestMethod]
    public void For_AnAuthorizationHeaderGivenWithH_LeavesNothingOut()
    {
        var http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Digest, Headers = ["Authorization: mine"] };

        var request = GeneratedRequest.From(Context(http, new("u", "p")));

        Assert.AreEqual("mine", request.Headers.Single(header => header.Key == "Authorization").Value);
        Assert.IsEmpty(request.Omissions);
    }

    private static void AssertLeftOut(GeneratedRequest request, string reason)
    {
        Assert.IsFalse(request.Headers.Any(header => header.Key == "Authorization"));
        StringAssert.Contains(request.Omissions.Single(), reason);
        StringAssert.Contains(CSharpProgram.For([request]), "// Left out: " + request.Omissions[0]);
        StringAssert.Contains(PowerShellScript.For([request]), "# Left out: " + request.Omissions[0]);
    }

    private static TransferContext Context(HttpRequestOptions http, NetworkCredential? credentials = null, TimeCondition? condition = null) =>
        new() { Url = CurlUrl.Parse("http://h/"), Output = Stream.Null, Http = http, Credentials = credentials, TimeCondition = condition };
}
