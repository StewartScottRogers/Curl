using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using Curl.Core.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins how <see cref="RedirectFollower" /> follows <c>-L</c> redirects, each rule measured
/// against curl 8.21.0 (mingw, Schannel) with <c>Record-CurlExchange.ps1</c> on 2026-09-26;
/// the commands and bytes are in BL-203's notes.
/// </summary>
[TestClass]
public sealed class RedirectFollowerTests
{
    private const string First = "http://127.0.0.1:18203/a";
    private const string Next = "http://127.0.0.1:18203/next";

    private static readonly BytesBody PostBody = new(new byte[] { (byte)'x', (byte)'=', (byte)'1' }, "application/x-www-form-urlencoded");

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task FollowAsync_WithoutLocation_ReturnsDispatcherResultUnchanged()
    {
        TransferResult redirect = Redirect(301, Next);
        ScriptedHandler handler = new(redirect);

        TransferResult result = await Follow(handler, Context(new HttpRequestOptions()));

        Diagnostics.Assert("result is the same instance", true, ReferenceEquals(redirect, result));
        Assert.AreSame(redirect, result);
        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
    }

    [TestMethod]
    public async Task FollowAsync_NoHttpOptions_ReturnsDispatcherResultUnchanged()
    {
        TransferResult redirect = Redirect(301, Next);
        ScriptedHandler handler = new(redirect);

        TransferResult result = await Follow(handler, new TransferContext { Url = CurlUrl.Parse(First), Output = Stream.Null });

        Diagnostics.Assert("result is the same instance", true, ReferenceEquals(redirect, result));
        Assert.AreSame(redirect, result);
    }

    [TestMethod]
    public async Task FollowAsync_ChainFollowedToItsEnd_TellsTheHandlerOnceWithTheFirstContextAndTheMergedResult()
    {
        ScriptedHandler handler = new(Redirect(302, Next), TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 200 } });
        TransferContext first = Context(Location());

        TransferResult result = await Follow(handler, first, new RedirectPolicy { MaxRedirects = 3 });

        Assert.HasCount(2, handler.Contexts);
        Assert.HasCount(1, handler.ChainsFinished);
        Assert.AreSame(first, handler.ChainsFinished[0].First);
        Assert.AreSame(result, handler.ChainsFinished[0].Result);
    }

    [TestMethod]
    public async Task FollowAsync_HopRefusedByMaxRedirs_StillTellsTheHandlerOnceWithTheRefusal()
    {
        ScriptedHandler handler = new(Redirect(302, Next));

        TransferResult result = await Follow(handler, Context(Location()), new RedirectPolicy { MaxRedirects = 0 });

        Assert.HasCount(1, handler.Contexts);
        Assert.HasCount(1, handler.ChainsFinished);
        Assert.AreSame(result, handler.ChainsFinished[0].Result);
        Assert.IsFalse(result.IsSuccess);
    }

    [TestMethod]
    public async Task FollowAsync_WithoutLocation_TellsTheHandlerOnceWithTheDispatchersResult()
    {
        ScriptedHandler handler = new(TransferResult.Success(3));

        TransferResult result = await Follow(handler, Context(new HttpRequestOptions()));

        Assert.HasCount(1, handler.ChainsFinished);
        Assert.AreSame(result, handler.ChainsFinished[0].Result);
    }

    [TestMethod]
    public async Task FollowAsync_NullArguments_Throw()
    {
        RedirectFollower follower = new(new ProtocolDispatcher([]));

        Diagnostics.Arrange("calls", "FollowAsync(null, policy), FollowAsync(context, null)");

        ArgumentNullException nullContext = await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await follower.FollowAsync(null!, new RedirectPolicy()));
        ArgumentNullException nullPolicy = await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await follower.FollowAsync(Context(Location()), null!));

        Diagnostics.Act("null context exception parameter", nullContext.ParamName);
        Diagnostics.Act("null policy exception parameter", nullPolicy.ParamName);
        Diagnostics.Assert("null context exception", nameof(ArgumentNullException), nullContext.GetType().Name);
        Diagnostics.Assert("null policy exception", nameof(ArgumentNullException), nullPolicy.GetType().Name);
    }

    [TestMethod]
    [DataRow("http://example.net/tes t case=/6620002", "http://example.net/tes%20t%20case=/6620002", DisplayName = "space in the path (upstream test662)")]
    [DataRow("http://h/a b?n=d a#f g", "http://h/a%20b?n=d+a#f%20g", DisplayName = "space in the query is +")]
    [DataRow("http://h/#x?a b", "http://h/#x?a%20b", DisplayName = "question mark in the fragment")]
    [DataRow("http://h/?n=Ø¢", "http://h/?n=%D8%A2", DisplayName = "raw bytes as themselves (upstream test1138)")]
    [DataRow("http://h/x~", "http://h/x~", DisplayName = "ASCII unchanged")]
    [DataRow("http://h/Ā", "http://h/Ā", DisplayName = "character above Latin-1 unchanged")]
    [DataRow("http://åäö.se:8990/20460001", "http://åäö.se:8990/20460001", DisplayName = "IDN host as text kept (upstream test2046)")]
    [DataRow("http://Ā å.se/x y", "http://Ā å.se/x%20y", DisplayName = "authority above Latin-1 kept as text")]
    [DataRow("http://Ã¥.se/Ã¥", "http://%C3%A5.se/%C3%A5", DisplayName = "authority of raw UTF-8 header bytes escaped")]
    [DataRow("mailto:å", "mailto:%E5", DisplayName = "no authority")]
    public void EncodedForFollow_Target_EncodesAsCurlFollows(string target, string expected) =>
        Assert.AreEqual(expected, RedirectFollower.EncodedForFollow(target));

    [TestMethod]
    public async Task FollowAsync_AbsoluteLocationWithSpace_FollowsItEncoded()
    {
        ScriptedHandler handler = new(
            Redirect(302, "http://127.0.0.1:18203/b c"),
            Ok(200, 5));

        TransferResult result = await Follow(handler, Context(Location()));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("http://127.0.0.1:18203/b%20c", handler.Contexts[1].Url.OriginalString);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:18203/echo?q=a b", "http://127.0.0.1:18203/echo?q=a+b", DisplayName = "space in the query is +")]
    [DataRow("http://127.0.0.1:18203/echo#frag ment", "http://127.0.0.1:18203/echo#frag%20ment", DisplayName = "space in the fragment is %20")]
    [DataRow("http://127.0.0.1:18203/b c?q=a b#f g", "http://127.0.0.1:18203/b%20c?q=a+b#f%20g", DisplayName = "path, query and fragment")]
    public async Task FollowAsync_AbsoluteLocationWithSpace_ReportsTheEncodedEffectiveUrl(string location, string expectedEffectiveUrl)
    {
        // curl 8.23.0: curl -sS -L -o NUL -w "[%{url_effective}]" against a 302 whose Location holds the space (STD-294, BL-6400).
        ScriptedHandler handler = new(Redirect(302, location), Ok(200, 5));

        TransferResult result = await Follow(handler, Context(Location()));

        Assert.AreEqual(expectedEffectiveUrl, result.Report!.EffectiveUrl);
    }

    [TestMethod]
    public void SpacesEncodedForEffectiveUrl_HeaderBytesAndSpaces_EncodesOnlyTheSpaces()
    {
        Assert.AreEqual("http://h/Ø¢%20x?n=d+a#f%20g", RedirectFollower.SpacesEncodedForEffectiveUrl("http://h/Ø¢ x?n=d a#f g"));
    }

    [TestMethod]
    public async Task FollowAsync_TwoRedirectsThenOk_ReachesEachTargetAndReportsCountAndEffectiveUrl()
    {
        ScriptedHandler handler = new(
            Redirect(302, "http://127.0.0.1:18203/b"),
            Redirect(301, Next),
            Ok(200, 5));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("result.BytesTransferred", 5, result.BytesTransferred);
        Assert.AreEqual(5, result.BytesTransferred);
        Diagnostics.Assert("handler.Contexts.Select(context => context.Url.OriginalString).ToArray()", string.Join(", ", new[] { First, "http://127.0.0.1:18203/b", Next }), string.Join(", ", handler.Contexts.Select(context => context.Url.OriginalString).ToArray()));
        CollectionAssert.AreEqual(
            new[] { First, "http://127.0.0.1:18203/b", Next },
            handler.Contexts.Select(context => context.Url.OriginalString).ToArray());
        Diagnostics.Assert("result.Report!.RedirectCount", 2, result.Report!.RedirectCount);
        Assert.AreEqual(2, result.Report!.RedirectCount);
        Diagnostics.Assert("result.Report.EffectiveUrl", Next, result.Report.EffectiveUrl);
        Assert.AreEqual(Next, result.Report.EffectiveUrl);
        Diagnostics.Assert("result.Report.ResponseCode", 200, result.Report.ResponseCode);
        Assert.AreEqual(200, result.Report.ResponseCode);
    }

    [TestMethod]
    public async Task FollowAsync_AutoReferer_SendsEachHopThePreviousUrlWithoutUserOrFragmentAndReportsTheLast()
    {
        // curl -e ";auto" -L sends the previous URL, query kept, user and fragment dropped (BL-361 Notes).
        ScriptedHandler handler = new(
            Redirect(302, "https://h.example/b"),
            Redirect(302, Next),
            Ok(200, 0));

        TransferResult result = await Follow(
            handler, Context(Location() with { AutoReferer = true, Referer = "http://r/" }, url: "http://u:p@127.0.0.1:18203/a?q=1#f"));

        Diagnostics.Assert("handler.Contexts.Select(context => context.Http!.Referer).ToArray()", string.Join(", ", new[] { "http://r/", "http://127.0.0.1:18203/a?q=1", "https://h.example/b" }), string.Join(", ", handler.Contexts.Select(context => context.Http!.Referer).ToArray()));
        CollectionAssert.AreEqual(
            new[] { "http://r/", "http://127.0.0.1:18203/a?q=1", "https://h.example/b" },
            handler.Contexts.Select(context => context.Http!.Referer).ToArray());
        Diagnostics.Assert("result.Report!.Referer", "https://h.example/b", result.Report!.Referer);
        Assert.AreEqual("https://h.example/b", result.Report!.Referer);
    }

    [TestMethod]
    public async Task FollowAsync_HopToAnotherHost_MarksOnlyThatHopFollowedToAnotherOrigin()
    {
        // curl keeps a custom Host only while a follow is at the first URL's origin, so a hop back
        // there has it again (upstream test184; curl 8.24.0 measured, BL-7002).
        ScriptedHandler handler = new(
            Redirect(302, "http://YET.another.host/b"),
            Redirect(302, "http://h.example/c"),
            Ok(200, 0));

        await Follow(handler, Context(Location(), url: "http://h.example/a"));

        CollectionAssert.AreEqual(
            new[] { false, true, false },
            handler.Contexts.Select(context => context.Http!.FollowedToAnotherOrigin).ToArray());
    }

    [TestMethod]
    [DataRow("http://h.example:81/b", false, true)]
    [DataRow("http://h.example:81/b", true, true)]
    [DataRow("https://h.example/b", false, true)]
    [DataRow("https://h.example:80/b", false, true)]
    [DataRow("http://H.EXAMPLE:80/b", false, false)]
    public async Task FollowAsync_HopToTheSameHostName_MarksItFollowedToAnotherOriginWhenPortOrSchemeDiffers(string location, bool trusted, bool expected)
    {
        // curl 8.24.0 sends the URL's own Host to another port, even with --location-trusted (BL-7002).
        ScriptedHandler handler = new(Redirect(302, location), Ok(200, 0));

        await Follow(handler, Context(Location(), url: "http://h.example/a"), new RedirectPolicy { LocationTrusted = trusted });

        Assert.AreEqual(expected, handler.Contexts[1].Http!.FollowedToAnotherOrigin);
    }

    [TestMethod]
    public async Task FollowAsync_WithoutAutoReferer_SendsEveryHopTheGivenRefererAndReportsIt()
    {
        ScriptedHandler handler = new(Redirect(302, Next), Ok(200, 0));

        TransferResult result = await Follow(handler, Context(Location() with { Referer = "http://r/" }));

        Diagnostics.Assert("handler.Contexts.Select(context => context.Http!.Referer).ToArray()", string.Join(", ", new[] { "http://r/", "http://r/" }), string.Join(", ", handler.Contexts.Select(context => context.Http!.Referer).ToArray()));
        CollectionAssert.AreEqual(
            new[] { "http://r/", "http://r/" },
            handler.Contexts.Select(context => context.Http!.Referer).ToArray());
        Diagnostics.Assert("result.Report!.Referer", "http://r/", result.Report!.Referer);
        Assert.AreEqual("http://r/", result.Report!.Referer);
    }

    [TestMethod]
    public async Task FollowAsync_RefusedRedirect_ReportsTheRefererOfTheLastRequestSent()
    {
        ScriptedHandler handler = new(Redirect(302, Next), Redirect(302, "http://127.0.0.1:18203/c"));

        TransferResult result = await Follow(
            handler, Context(Location() with { AutoReferer = true }), new RedirectPolicy { MaxRedirects = 1 });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.TooManyRedirects, result.ExitCode);
        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
        Diagnostics.Assert("result.Report!.Referer", First, result.Report!.Referer);
        Assert.AreEqual(First, result.Report!.Referer);
    }

    [TestMethod]
    public async Task FollowAsync_NoRedirect_ReportsZeroRedirectsAndNoEffectiveUrl()
    {
        ScriptedHandler handler = new(Ok(200, 3));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.Report!.RedirectCount", 0, result.Report!.RedirectCount);
        Assert.AreEqual(0, result.Report!.RedirectCount);
        Diagnostics.Assert("result.Report.EffectiveUrl", null, result.Report.EffectiveUrl);
        Assert.IsNull(result.Report.EffectiveUrl);
    }

    [TestMethod]
    [DataRow(0, 1)]
    [DataRow(1, 2)]
    [DataRow(2, 3)]
    public async Task FollowAsync_OverTheLimit_Exits47MaximumRedirectsFollowed(int maxRedirects, int requests)
    {
        // curl -sS -L --max-redirs 0 http://127.0.0.1:18203/a, answered 301 Location: /next
        // -> one request, exit 47, "curl: (47) Maximum (0) redirects followed".
        ScriptedHandler handler = new(Redirect(301, Next));

        TransferResult result = await Follow(handler, Context(Location()), new RedirectPolicy { MaxRedirects = maxRedirects });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.TooManyRedirects, result.ExitCode);
        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", $"Maximum ({maxRedirects}) redirects followed", result.ErrorMessage);
        Assert.AreEqual($"Maximum ({maxRedirects}) redirects followed", result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", requests, handler.Contexts.Count());
        Assert.HasCount(requests, handler.Contexts);
        Diagnostics.Assert("result.Report!.RedirectCount", maxRedirects, result.Report!.RedirectCount);
        Assert.AreEqual(maxRedirects, result.Report!.RedirectCount);
    }

    [TestMethod]
    public async Task FollowAsync_DefaultLimit_Follows50ThenExits47()
    {
        ScriptedHandler handler = new(Redirect(302, Next));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.TooManyRedirects, result.ExitCode);
        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", "Maximum (50) redirects followed", result.ErrorMessage);
        Assert.AreEqual("Maximum (50) redirects followed", result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", 51, handler.Contexts.Count());
        Assert.HasCount(51, handler.Contexts);
    }

    [TestMethod]
    public async Task FollowAsync_HopResends_CountTowardTheChainsRedirects()
    {
        // curl counts each 417 resend as a followed redirect, sharing -L's count (BL-396 Notes).
        TransferResult resent = Redirect(302, Next) with { Report = Redirect(302, Next).Report! with { RedirectCount = 2 } };
        ScriptedHandler handler = new(resent, Ok(200, 0));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("handler.Contexts[0].Http!.RedirectsFollowed", 0, handler.Contexts[0].Http!.RedirectsFollowed);
        Assert.AreEqual(0, handler.Contexts[0].Http!.RedirectsFollowed);
        Diagnostics.Assert("handler.Contexts[1].Http!.RedirectsFollowed", 3, handler.Contexts[1].Http!.RedirectsFollowed);
        Assert.AreEqual(3, handler.Contexts[1].Http!.RedirectsFollowed);
        Diagnostics.Assert("result.Report!.RedirectCount", 3, result.Report!.RedirectCount);
        Assert.AreEqual(3, result.Report!.RedirectCount);
    }

    [TestMethod]
    public async Task FollowAsync_HopsResponseHeaders_AreSentToTheNextHopAsStoredBeforeIt()
    {
        // curl counts every header a transfer stores, its hops' included, toward 5000 (BL-1448 Notes).
        TransferResult first = Redirect(302, Next) with { Report = Redirect(302, Next).Report! with { ResponseHeadersStored = 3002 } };
        TransferResult second = Redirect(302, Next) with { Report = Redirect(302, Next).Report! with { ResponseHeadersStored = 4000 } };
        ScriptedHandler handler = new(first, second, Ok(200, 0));

        await Follow(handler, Context(Location()));

        Diagnostics.Assert("handler.Contexts[0].Http!.ResponseHeadersStored", 0, handler.Contexts[0].Http!.ResponseHeadersStored);
        Assert.AreEqual(0, handler.Contexts[0].Http!.ResponseHeadersStored);
        Diagnostics.Assert("handler.Contexts[1].Http!.ResponseHeadersStored", 3002, handler.Contexts[1].Http!.ResponseHeadersStored);
        Assert.AreEqual(3002, handler.Contexts[1].Http!.ResponseHeadersStored);
        Diagnostics.Assert("handler.Contexts[2].Http!.ResponseHeadersStored", 4000, handler.Contexts[2].Http!.ResponseHeadersStored);
        Assert.AreEqual(4000, handler.Contexts[2].Http!.ResponseHeadersStored);
    }

    [TestMethod]
    public async Task FollowAsync_HopsPickedAuthScheme_IsSentToTheNextHop()
    {
        // libcurl keeps the scheme --anyauth picked across redirects (upstream test1088, BL-1819).
        TransferResult first = Redirect(302, Next) with { Report = Redirect(302, Next).Report! with { AuthSchemePicked = HttpAuthSchemes.Basic } };
        ScriptedHandler handler = new(first, Ok(200, 0));

        await Follow(handler, Context(Location()));

        Diagnostics.Assert("handler.Contexts[0].Http!.AuthSchemePicked", HttpAuthSchemes.None, handler.Contexts[0].Http!.AuthSchemePicked);
        Assert.AreEqual(HttpAuthSchemes.None, handler.Contexts[0].Http!.AuthSchemePicked);
        Diagnostics.Assert("handler.Contexts[1].Http!.AuthSchemePicked", HttpAuthSchemes.Basic, handler.Contexts[1].Http!.AuthSchemePicked);
        Assert.AreEqual(HttpAuthSchemes.Basic, handler.Contexts[1].Http!.AuthSchemePicked);
    }

    [TestMethod]
    [DataRow(Next, "Digest nc=00000001", DisplayName = "same-origin")]
    [DataRow("http://localhost:18203/next", null, DisplayName = "other-host")]
    public async Task FollowAsync_HopsDigestAuthorizationSent_IsKeptOnlyForAHopThatMayBeSentCredentials(string target, string? expected)
    {
        // curl keeps its Digest nonce across a same-host redirect and counts it on (upstream test1286, BL-2252).
        TransferResult first = Redirect(302, target) with { Report = Redirect(302, target).Report! with { DigestAuthorizationSent = "Digest nc=00000001" } };
        ScriptedHandler handler = new(first, Ok(200, 0));

        await Follow(handler, Context(Location(), credentials: true));

        Diagnostics.Assert("handler.Contexts[0].Http!.KeptDigestAuthorization", null, handler.Contexts[0].Http!.KeptDigestAuthorization);
        Assert.IsNull(handler.Contexts[0].Http!.KeptDigestAuthorization);
        Diagnostics.Assert("handler.Contexts[1].Http!.KeptDigestAuthorization", expected, handler.Contexts[1].Http!.KeptDigestAuthorization);
        Assert.AreEqual(expected, handler.Contexts[1].Http!.KeptDigestAuthorization);
    }

    [TestMethod]
    [DataRow(Next, DisplayName = "same-origin")]
    [DataRow("http://localhost:18203/next", DisplayName = "other-host")]
    public async Task FollowAsync_HopsProxyDigestAuthorizationSent_IsKeptForEveryLaterHop(string target)
    {
        // curl 8.23.0 keeps its proxy Digest state across the redirects it follows, so the proxy asks once (STD-458).
        TransferResult first = Redirect(302, target) with { Report = Redirect(302, target).Report! with { ProxyDigestAuthorizationSent = "Digest nc=00000001" } };
        ScriptedHandler handler = new(first, Ok(200, 0));

        await Follow(handler, Context(Location(), credentials: true));

        Assert.IsNull(handler.Contexts[0].Http!.KeptProxyDigestAuthorization);
        Assert.AreEqual("Digest nc=00000001", handler.Contexts[1].Http!.KeptProxyDigestAuthorization);
    }

    // curl 8.24.0 keeps the proxy's picked scheme and nonce over every redirect, the server's nonce only on its own origin (measured, BL-7542).
    [TestMethod]
    [DataRow(Next, true, DisplayName = "same-origin")]
    [DataRow("http://localhost:18203/next", false, DisplayName = "other-host")]
    public async Task FollowAsync_HopHeldDigestNonces_KeepsTheServersOnlyOnItsOrigin(string target, bool keepsServers)
    {
        TransferResult first = Redirect(302, target) with
        {
            Report = Redirect(302, target).Report! with { HoldsDigestNonce = true, HoldsProxyDigestNonce = true, ProxyAuthSchemePicked = HttpAuthSchemes.Basic },
        };
        ScriptedHandler handler = new(first, Ok(200, 0));

        await Follow(handler, Context(Location(), credentials: true));

        Assert.AreEqual(keepsServers, handler.Contexts[1].Http!.HoldsDigestNonce);
        Assert.IsTrue(handler.Contexts[1].Http!.HoldsProxyDigestNonce);
        Assert.AreEqual(HttpAuthSchemes.Basic, handler.Contexts[1].Http!.ProxyAuthSchemePicked);
    }

    [TestMethod]
    public async Task FollowAsync_AfterAnHttp10Response_SendsEveryLaterHopAsHttp10()
    {
        // curl sends every later request of a transfer as HTTP/1.0 once a response in it was,
        // which fails a -T - hop with exit 25 (upstream test1073, BL-2037).
        TransferResult http10 = Redirect(302, Next) with { Report = Redirect(302, Next).Report! with { HttpVersion = System.Net.HttpVersion.Version10 } };
        TransferResult http11 = Redirect(302, Next) with { Report = Redirect(302, Next).Report! with { HttpVersion = System.Net.HttpVersion.Version11 } };
        ScriptedHandler handler = new(http10, http11, Ok(200, 0));

        await Follow(handler, Context(Location()));

        Diagnostics.Assert("handler.Contexts[0].Http!.EarlierResponseWasHttp10", false, handler.Contexts[0].Http!.EarlierResponseWasHttp10);
        Assert.IsFalse(handler.Contexts[0].Http!.EarlierResponseWasHttp10);
        Diagnostics.Assert("handler.Contexts[1].Http!.EarlierResponseWasHttp10", true, handler.Contexts[1].Http!.EarlierResponseWasHttp10);
        Assert.IsTrue(handler.Contexts[1].Http!.EarlierResponseWasHttp10);
        Diagnostics.Assert("handler.Contexts[2].Http!.EarlierResponseWasHttp10", true, handler.Contexts[2].Http!.EarlierResponseWasHttp10);
        Assert.IsTrue(handler.Contexts[2].Http!.EarlierResponseWasHttp10);
    }

    [TestMethod]
    public async Task FollowAsync_HopResendsReachTheLimit_Exits47BeforeTheNextHop()
    {
        TransferResult resent = Redirect(302, Next) with { Report = Redirect(302, Next).Report! with { RedirectCount = 3 } };
        ScriptedHandler handler = new(resent);

        TransferResult result = await Follow(handler, Context(Location()), new RedirectPolicy { MaxRedirects = 3 });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.TooManyRedirects, result.ExitCode);
        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", "Maximum (3) redirects followed", result.ErrorMessage);
        Assert.AreEqual("Maximum (3) redirects followed", result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
        Diagnostics.Assert("result.Report!.RedirectCount", 3, result.Report!.RedirectCount);
        Assert.AreEqual(3, result.Report!.RedirectCount);
    }

    [TestMethod]
    public async Task FollowAsync_NegativeLimit_FollowsWithoutLimit()
    {
        TransferResult[] script = [.. Enumerable.Repeat(Redirect(302, Next), 60), Ok(200, 1)];
        ScriptedHandler handler = new(script);

        TransferResult result = await Follow(handler, Context(Location()), new RedirectPolicy { MaxRedirects = -1 });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("result.Report!.RedirectCount", 60, result.Report!.RedirectCount);
        Assert.AreEqual(60, result.Report!.RedirectCount);
    }

    [TestMethod]
    public async Task FollowAsync_LimitReachedOnDisallowedScheme_Exits47First()
    {
        // curl -sS -L --max-redirs 0, Location: file:///x -> "Maximum (0) redirects followed".
        ScriptedHandler handler = new(Redirect(302, "file:///x"));

        TransferResult result = await Follow(handler, Context(Location()), new RedirectPolicy { MaxRedirects = 0 });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.TooManyRedirects, result.ExitCode);
        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
    }

    [TestMethod]
    [DataRow(301)]
    [DataRow(302)]
    [DataRow(303)]
    public async Task FollowAsync_PostAnswered30x_BecomesGetWithNoBody(int status)
    {
        // curl -L --max-redirs 1 -d x=1: POST /a, then GET /next with no body, on 301, 302 and 303.
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));

        await Follow(handler, Context(Location() with { Body = PostBody }, postData: true));

        ITransferContext second = handler.Contexts[1];
        Diagnostics.Assert("second.Http!.Body", null, second.Http!.Body);
        Assert.IsNull(second.Http!.Body);
        Diagnostics.Assert("second.PostData", null, second.PostData);
        Assert.IsNull(second.PostData);
    }

    [TestMethod]
    [DataRow(301)]
    [DataRow(302)]
    [DataRow(303)]
    public async Task FollowAsync_PostAnswered30xWithMatchingPostOption_StaysPost(int status)
    {
        // curl -L --max-redirs 1 --post301 (--post302, --post303) -d x=1: both requests POST x=1.
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));
        RedirectPolicy policy = new()
        {
            KeepPostOn301 = status == 301,
            KeepPostOn302 = status == 302,
            KeepPostOn303 = status == 303,
        };

        await Follow(handler, Context(Location() with { Body = PostBody }, postData: true), policy);

        ITransferContext second = handler.Contexts[1];
        Diagnostics.Assert("second.Http!.Body is the same instance", true, ReferenceEquals(PostBody, second.Http!.Body));
        Assert.AreSame(PostBody, second.Http!.Body);
        Diagnostics.Assert("second.PostData is not null", true, second.PostData is not null);
        Assert.IsNotNull(second.PostData);
    }

    [TestMethod]
    [DataRow(301)]
    [DataRow(302)]
    [DataRow(303)]
    public async Task FollowAsync_PostAnswered30xWithOtherPostOption_BecomesGet(int status)
    {
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));
        RedirectPolicy policy = new()
        {
            KeepPostOn301 = status != 301,
            KeepPostOn302 = status != 302,
            KeepPostOn303 = status != 303,
        };

        await Follow(handler, Context(Location() with { Body = PostBody }), policy);

        Diagnostics.Assert("handler.Contexts[1].Http!.Body", null, handler.Contexts[1].Http!.Body);
        Assert.IsNull(handler.Contexts[1].Http!.Body);
    }

    [TestMethod]
    [DataRow(307)]
    [DataRow(308)]
    public async Task FollowAsync_PostAnswered307Or308_StaysPost(int status)
    {
        // curl -L --max-redirs 1 -d x=1, 307: both requests POST x=1.
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));

        await Follow(handler, Context(Location() with { Body = PostBody }));

        Diagnostics.Assert("handler.Contexts[1].Http!.Body is the same instance", true, ReferenceEquals(PostBody, handler.Contexts[1].Http!.Body));
        Assert.AreSame(PostBody, handler.Contexts[1].Http!.Body);
    }

    [TestMethod]
    [DataRow(307)]
    [DataRow(308)]
    public async Task FollowAsync_SeekableStreamBodyAnswered307Or308_ResendsItFromItsStart(int status)
    {
        // curl -L --max-redirs 1 -F a=b -F f=@file.txt, 307 or 308: both POSTs carry the
        // same 297-byte multipart body, boundary and all (BL-298 Notes).
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));
        StreamBody body = new(new MemoryStream([1, 2, 3]), 3, "multipart/form-data; boundary=b");

        await Follow(handler, Context(Location() with { Body = body }));

        Diagnostics.Assert("handler.StreamBodies count", 2, handler.StreamBodies.Count());
        Assert.HasCount(2, handler.StreamBodies);
        Diagnostics.Assert("handler.StreamBodies[0]", string.Join(", ", new byte[] { 1, 2, 3 }), string.Join(", ", handler.StreamBodies[0]));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, handler.StreamBodies[0]);
        Diagnostics.Assert("handler.StreamBodies[1]", string.Join(", ", new byte[] { 1, 2, 3 }), string.Join(", ", handler.StreamBodies[1]));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, handler.StreamBodies[1]);
    }

    [TestMethod]
    [DataRow(307)]
    [DataRow(308)]
    public async Task FollowAsync_NonSeekableStreamBodyAnswered307Or308OnWindows_FailsTheNextHopWithReadError(int status)
    {
        // curl -sS -L --max-redirs 1 -w "[%{http_code}|%{num_redirects}|%{url_effective}|%{redirect_url}]"
        // -F f=@\\.\pipe\name, 307: exit 26, "curl: (26) read error getting mime data",
        // stdout [307|1|http://127.0.0.1:18380/next|] (BL-359 Notes).
        TransferResult result = await FollowNonSeekableBody(status, runsOnWindows: true);

        AssertRewindFailure(result, status, CurlExitCode.ReadError, "read error getting mime data");
    }

    [TestMethod]
    [DataRow(307)]
    [DataRow(308)]
    public async Task FollowAsync_NonSeekableStreamBodyAnswered307Or308OffWindows_FailsTheNextHopWithCannotRewind(int status)
    {
        // Linux, OpenSSL build: curl -L -sS -F "f=@<fifo>" -w "[%{http_code}|%{num_redirects}|%{url_effective}|%{redirect_url}]",
        // 307: exit 65, "curl: (65) Cannot rewind mime/post data",
        // stdout [307|1|http://172.26.96.1:18402/second|] (BL-402 Notes).
        TransferResult result = await FollowNonSeekableBody(status, runsOnWindows: false);

        AssertRewindFailure(result, status, CurlExitCode.SendFailRewind, "Cannot rewind mime/post data");
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task FollowAsync_NonSeekableStreamBodyWithDefaultPlatformOnWindows_FailsWithReadError()
    {
        TransferResult result = await FollowNonSeekableBody(307, runsOnWindows: null);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.ReadError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.ReadError, result.ExitCode);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task FollowAsync_NonSeekableStreamBodyWithDefaultPlatformOffWindows_FailsWithCannotRewind()
    {
        TransferResult result = await FollowNonSeekableBody(307, runsOnWindows: null);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.SendFailRewind, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SendFailRewind, result.ExitCode);
    }

    [TestMethod]
    public async Task FollowAsync_NonSeekableStreamBodyAnswered302_DropsItAndFollows()
    {
        ScriptedHandler handler = new(Redirect(302, Next), Ok(200, 0));
        StreamBody body = new(new NonSeekableStream([1, 2, 3]), null, "multipart/form-data; boundary=b");

        TransferResult result = await Follow(handler, Context(Location() with { Body = body }));

        Diagnostics.Assert("result.IsSuccess", true, result.IsSuccess);
        Assert.IsTrue(result.IsSuccess);
        Diagnostics.Assert("handler.Contexts count", 2, handler.Contexts.Count());
        Assert.HasCount(2, handler.Contexts);
        Diagnostics.Assert("handler.Contexts[1].Http!.Body", null, handler.Contexts[1].Http!.Body);
        Assert.IsNull(handler.Contexts[1].Http!.Body);
    }

    [TestMethod]
    public async Task FollowAsync_StreamBodyAnswered302_DropsItWithoutRewinding()
    {
        ScriptedHandler handler = new(Redirect(302, Next), Ok(200, 0));
        MemoryStream content = new([1, 2, 3]);

        await Follow(handler, Context(Location() with { Body = new StreamBody(content, 3, "multipart/form-data; boundary=b") }));

        Diagnostics.Assert("handler.StreamBodies count", 1, handler.StreamBodies.Count());
        Assert.HasCount(1, handler.StreamBodies);
        Diagnostics.Assert("handler.Contexts[1].Http!.Body", null, handler.Contexts[1].Http!.Body);
        Assert.IsNull(handler.Contexts[1].Http!.Body);
        Diagnostics.Assert("content.Position", 3L, content.Position);
        Assert.AreEqual(3L, content.Position);
    }

    [TestMethod]
    public async Task FollowAsync_CustomMethodPostAnswered301_KeepsMethodDropsBody()
    {
        // curl -L --max-redirs 1 -X POST -d x=1, 301: "POST /next" with no body.
        ScriptedHandler handler = new(Redirect(301, Next), Ok(200, 0));

        await Follow(handler, Context(Location() with { CustomMethod = "POST", Body = PostBody }));

        HttpRequestOptions second = handler.Contexts[1].Http!;
        Diagnostics.Assert("second.CustomMethod", "POST", second.CustomMethod);
        Assert.AreEqual("POST", second.CustomMethod);
        Diagnostics.Assert("second.Body", null, second.Body);
        Assert.IsNull(second.Body);
    }

    // ---- -X with -L and --follow (curl 8.21.0, measured, BL-627 Notes) ---------------

    [TestMethod]
    [DataRow(false, 301, "PUT", false)]
    [DataRow(false, 302, "PUT", false)]
    [DataRow(false, 303, "PUT", false)]
    [DataRow(false, 307, "PUT", true)]
    [DataRow(true, 301, null, false)]
    [DataRow(true, 302, null, false)]
    [DataRow(true, 303, null, false)]
    [DataRow(true, 307, "PUT", true)]
    [DataRow(true, 308, "PUT", true)]
    public async Task FollowAsync_CustomPutWithBody_SecondRequestAsCurlSendsIt(bool follow, int status, string? method, bool keepsBody)
    {
        // curl -L (or --follow) -X PUT -d x: -L sends PUT without the body on 301/302/303,
        // --follow sends GET; both send PUT with the body on 307 and 308.
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));

        await Follow(
            handler,
            Context(Location() with { CustomMethod = "PUT", Body = PostBody }, postData: true),
            new RedirectPolicy { DropsCustomMethodOnSwitchToGet = follow });

        ITransferContext second = handler.Contexts[1];
        Diagnostics.Assert("second.Http!.CustomMethod", method, second.Http!.CustomMethod);
        Assert.AreEqual(method, second.Http!.CustomMethod);
        Diagnostics.Assert("second.Http.Body is not null", keepsBody, second.Http.Body is not null);
        Assert.AreEqual(keepsBody, second.Http.Body is not null);
        Diagnostics.Assert("second.PostData is not null", keepsBody, second.PostData is not null);
        Assert.AreEqual(keepsBody, second.PostData is not null);
    }

    [TestMethod]
    [DataRow(false, 301, "DELETE")]
    [DataRow(false, 302, "DELETE")]
    [DataRow(false, 303, "DELETE")]
    [DataRow(true, 301, "DELETE")]
    [DataRow(true, 302, "DELETE")]
    [DataRow(true, 303, null)]
    [DataRow(true, 307, "DELETE")]
    public async Task FollowAsync_CustomDeleteWithoutBody_SecondRequestAsCurlSendsIt(bool follow, int status, string? method)
    {
        // curl -L (or --follow) -X DELETE: DELETE again, except --follow on a 303, which sends GET.
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));

        await Follow(
            handler,
            Context(Location() with { CustomMethod = "DELETE" }),
            new RedirectPolicy { DropsCustomMethodOnSwitchToGet = follow });

        Diagnostics.Assert("handler.Contexts[1].Http!.CustomMethod", method, handler.Contexts[1].Http!.CustomMethod);
        Assert.AreEqual(method, handler.Contexts[1].Http!.CustomMethod);
    }

    [TestMethod]
    public async Task FollowAsync_FollowCustomDeleteWithPost303Answered303_SendsGet()
    {
        // curl --follow --post303 -X DELETE: DELETE /a, GET /b - --post303 keeps only a body.
        ScriptedHandler handler = new(Redirect(303, Next), Ok(200, 0));

        await Follow(
            handler,
            Context(Location() with { CustomMethod = "DELETE" }),
            new RedirectPolicy { DropsCustomMethodOnSwitchToGet = true, KeepPostOn303 = true });

        Diagnostics.Assert("handler.Contexts[1].Http!.CustomMethod", null, handler.Contexts[1].Http!.CustomMethod);
        Assert.IsNull(handler.Contexts[1].Http!.CustomMethod);
    }

    [TestMethod]
    [DataRow(301)]
    [DataRow(307)]
    [DataRow(308)]
    public async Task FollowAsync_FirstOnlyCustomMethod_SecondRequestHasNoCustomMethod(int status)
    {
        // CURLFOLLOW_FIRSTONLY with CURLOPT_CUSTOMREQUEST "IGLOO": IGLOO /a, then the plain method (upstream 1574, 1575).
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));

        await Follow(
            handler,
            Context(Location() with { CustomMethod = "IGLOO", Body = PostBody }, postData: true),
            new RedirectPolicy { SendsCustomMethodFirstOnly = true, KeepPostOn301 = true });

        Diagnostics.Assert("first CustomMethod", "IGLOO", handler.Contexts[0].Http!.CustomMethod);
        Assert.AreEqual("IGLOO", handler.Contexts[0].Http!.CustomMethod);
        Diagnostics.Assert("second CustomMethod", null, handler.Contexts[1].Http!.CustomMethod);
        Assert.IsNull(handler.Contexts[1].Http!.CustomMethod);
        Assert.IsNotNull(handler.Contexts[1].Http!.Body);
    }

    [TestMethod]
    [DataRow(301)]
    [DataRow(302)]
    [DataRow(303)]
    public async Task FollowAsync_FollowCustomPutWithMatchingPostOption_KeepsMethodAndBody(int status)
    {
        // curl --follow --post301 (--post302, --post303) -X PUT -d x: PUT with the body again.
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));
        RedirectPolicy policy = new()
        {
            DropsCustomMethodOnSwitchToGet = true,
            KeepPostOn301 = status == 301,
            KeepPostOn302 = status == 302,
            KeepPostOn303 = status == 303,
        };

        await Follow(handler, Context(Location() with { CustomMethod = "PUT", Body = PostBody }), policy);

        HttpRequestOptions second = handler.Contexts[1].Http!;
        Diagnostics.Assert("second.CustomMethod", "PUT", second.CustomMethod);
        Assert.AreEqual("PUT", second.CustomMethod);
        Diagnostics.Assert("second.Body is the same instance", true, ReferenceEquals(PostBody, second.Body));
        Assert.AreSame(PostBody, second.Body);
    }

    [TestMethod]
    [DataRow(302, "PUT", true)]
    [DataRow(303, null, false)]
    public async Task FollowAsync_FollowCustomPutUpload_SecondRequestAsCurlSendsIt(int status, string? method, bool keepsUpload)
    {
        // curl --follow -X PUT -T file: PUT with the file again on a 302, GET with nothing on a 303.
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));

        await Follow(
            handler,
            Context(Location() with { CustomMethod = "PUT" }, upload: true),
            new RedirectPolicy { DropsCustomMethodOnSwitchToGet = true });

        ITransferContext second = handler.Contexts[1];
        Diagnostics.Assert("second.Http!.CustomMethod", method, second.Http!.CustomMethod);
        Assert.AreEqual(method, second.Http!.CustomMethod);
        Diagnostics.Assert("second.Upload is not null", keepsUpload, second.Upload is not null);
        Assert.AreEqual(keepsUpload, second.Upload is not null);
    }

    [TestMethod]
    public async Task FollowAsync_FollowMethodDroppedOnce_StaysDroppedOn307()
    {
        ScriptedHandler handler = new(Redirect(302, "http://127.0.0.1:18203/b"), Redirect(307, Next), Ok(200, 0));

        await Follow(
            handler,
            Context(Location() with { CustomMethod = "PUT", Body = PostBody }),
            new RedirectPolicy { DropsCustomMethodOnSwitchToGet = true });

        Diagnostics.Assert("handler.Contexts[2].Http!.CustomMethod", null, handler.Contexts[2].Http!.CustomMethod);
        Assert.IsNull(handler.Contexts[2].Http!.CustomMethod);
    }

    [TestMethod]
    public async Task FollowAsync_BodyDroppedOnce_StaysDroppedOn307()
    {
        ScriptedHandler handler = new(Redirect(302, "http://127.0.0.1:18203/b"), Redirect(307, Next), Ok(200, 0));

        await Follow(handler, Context(Location() with { Body = PostBody }));

        Diagnostics.Assert("handler.Contexts[2].Http!.Body", null, handler.Contexts[2].Http!.Body);
        Assert.IsNull(handler.Contexts[2].Http!.Body);
    }

    [TestMethod]
    [DataRow(307, true)]
    [DataRow(308, true)]
    [DataRow(303, false)]
    public async Task FollowAsync_ResumedUploadFromUnknownOffset_NextHopResumesOnlyWhenUploadKept(int status, bool expected)
    {
        // curl -L -C - -T up.txt: a 307 or 308 PUTs again with Content-Range; a 303 GETs with no upload.
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));
        TransferContext first = new()
        {
            Url = CurlUrl.Parse(First),
            Output = Stream.Null,
            Http = Location(),
            Upload = new MemoryStream([1, 2, 3]),
            ResumeUploadFromUnknownOffset = true,
        };

        await Follow(handler, first);

        Diagnostics.Assert("handler.Contexts[1].ResumeUploadFromUnknownOffset", expected, handler.Contexts[1].ResumeUploadFromUnknownOffset);
        Assert.AreEqual(expected, handler.Contexts[1].ResumeUploadFromUnknownOffset);
    }

    [TestMethod]
    public async Task FollowAsync_UploadAnswered303_DropsUpload()
    {
        // curl -L --max-redirs 1 -T up.txt, 303: PUT /a with "abc", then GET /next with no body.
        ScriptedHandler handler = new(Redirect(303, Next), Ok(200, 0));

        await Follow(handler, Context(Location(), upload: true));

        Diagnostics.Assert("handler.Contexts[1].Upload", null, handler.Contexts[1].Upload);
        Assert.IsNull(handler.Contexts[1].Upload);
    }

    [TestMethod]
    [DataRow(301)]
    [DataRow(302)]
    public async Task FollowAsync_UploadAnswered301Or302_KeepsUpload(int status)
    {
        // curl -L --max-redirs 1 -T up.txt, 301: PUT /a and PUT /next, both with "abc".
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));

        await Follow(handler, Context(Location(), upload: true));

        ITransferContext second = handler.Contexts[1];
        Diagnostics.Assert("second.Http!.CustomMethod", null, second.Http!.CustomMethod);
        Assert.IsNull(second.Http!.CustomMethod);
        Diagnostics.Assert("second.NoBody", false, second.NoBody);
        Assert.IsFalse(second.NoBody);
        Diagnostics.Assert("handler.Uploads count", 2, handler.Uploads.Count());
        Assert.HasCount(2, handler.Uploads);
        Diagnostics.Assert("handler.Uploads[1]", string.Join(", ", new byte[] { 1, 2, 3 }), string.Join(", ", handler.Uploads[1]));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, handler.Uploads[1]);
    }

    [TestMethod]
    [DataRow(301)]
    [DataRow(302)]
    [DataRow(307)]
    [DataRow(308)]
    public async Task FollowAsync_SeekableUploadRedirectKeepingPut_ResendsUploadFromItsStart(int status)
    {
        // curl -L --max-redirs 2 -T up.txt: every PUT hop sends "abc" with Content-Length: 3.
        ScriptedHandler handler = new(Redirect(status, "http://127.0.0.1:18203/b"), Redirect(status, Next), Ok(200, 0));

        await Follow(handler, Context(Location(), upload: true));

        Diagnostics.Assert("handler.Uploads count", 3, handler.Uploads.Count());
        Assert.HasCount(3, handler.Uploads);
        foreach (byte[] sent in handler.Uploads)
        {
            Diagnostics.Assert("sent", string.Join(", ", new byte[] { 1, 2, 3 }), string.Join(", ", sent));
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, sent);
        }
    }

    [TestMethod]
    [DataRow(301)]
    [DataRow(307)]
    public async Task FollowAsync_NonSeekableUploadRedirectKeepingPut_ResendsWhatIsLeftOfIt(int status)
    {
        // curl -L --max-redirs 1 -T - with "abc" on stdin: PUT /a sends chunked "abc", then
        // PUT /next sends an empty chunked body - stdin cannot be rewound (BL-253's notes).
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));
        TransferContext context = Context(Location(), uploadStream: new NonSeekableStream([1, 2, 3]));

        TransferResult result = await Follow(handler, context);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("handler.Uploads count", 2, handler.Uploads.Count());
        Assert.HasCount(2, handler.Uploads);
        Diagnostics.Assert("handler.Uploads[0]", string.Join(", ", new byte[] { 1, 2, 3 }), string.Join(", ", handler.Uploads[0]));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, handler.Uploads[0]);
        Diagnostics.Assert("handler.Uploads[1] count", 0, handler.Uploads[1].Count());
        Assert.IsEmpty(handler.Uploads[1]);
    }

    [TestMethod]
    public async Task FollowAsync_RewinderUploadAnswered307_RewindsItOnceAndResendsItWhole()
    {
        // An upload that cannot seek but rewinds through IUploadRewinder, as libcurl's read
        // callback does through CURLOPT_SEEKFUNCTION: both PUTs carry it whole (BL-2463).
        ScriptedHandler handler = new(Redirect(307, Next), Ok(200, 0));
        RewinderStream upload = new([1, 2, 3]);

        TransferResult result = await Follow(handler, Context(Location(), uploadStream: upload));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("upload.Rewinds", 1, upload.Rewinds);
        Assert.AreEqual(1, upload.Rewinds);
        Diagnostics.Assert("handler.Uploads count", 2, handler.Uploads.Count());
        Assert.HasCount(2, handler.Uploads);
        Diagnostics.Assert("handler.Uploads[1]", string.Join(", ", new byte[] { 1, 2, 3 }), string.Join(", ", handler.Uploads[1]));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, handler.Uploads[1]);
    }

    [TestMethod]
    public async Task FollowAsync_RewinderUploadWhoseRewindFails_EndsWithSendFailRewindAndTheRewindersMessage()
    {
        // curl 8.22.0's cr_in_rewind: a seek callback that fails ends the next hop with exit 65
        // and the callback's message, before it is sent (BL-2463).
        ScriptedHandler handler = new(Redirect(307, Next), Ok(200, 0));
        RewinderStream upload = new([1, 2, 3], "seek callback returned error 1");

        TransferResult result = await Follow(handler, Context(Location(), uploadStream: upload));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.SendFailRewind, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SendFailRewind, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", "seek callback returned error 1", result.ErrorMessage);
        Assert.AreEqual("seek callback returned error 1", result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
        Diagnostics.Assert("result.Report!.ResponseCode", 307, result.Report!.ResponseCode);
        Assert.AreEqual(307, result.Report!.ResponseCode);
        Diagnostics.Assert("result.Report.RedirectCount", 1, result.Report.RedirectCount);
        Assert.AreEqual(1, result.Report.RedirectCount);
    }

    [TestMethod]
    public async Task FollowAsync_SeekableUploadThatCannotGoBack_EndsWithSendFailRewindAndTheStreamsMessage()
    {
        // A sized read-callback upload with no seek callback seeks but cannot go back: the next
        // hop ends with exit 65 and its message, never an escaping IOException (upstream test3034, BL-2703).
        ScriptedHandler handler = new(Redirect(307, Next), Ok(200, 0));
        OneWayStream upload = new([1, 2, 3]);

        TransferResult result = await Follow(handler, Context(Location(), uploadStream: upload));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.SendFailRewind, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SendFailRewind, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", OneWayStream.Message, result.ErrorMessage);
        Assert.AreEqual(OneWayStream.Message, result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
    }

    [TestMethod]
    public async Task FollowAsync_RewinderUploadNeverRead_AsksForNoRewind()
    {
        // curl rewinds nothing when the read callback was never called (cr_in_rewind's read_len).
        ScriptedHandler handler = new(Redirect(307, Next), Ok(200, 0)) { ReadsUploads = false };
        RewinderStream upload = new([1, 2, 3], "seek callback returned error 1");

        TransferResult result = await Follow(handler, Context(Location(), uploadStream: upload));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("upload.Rewinds", 0, upload.Rewinds);
        Assert.AreEqual(0, upload.Rewinds);
        Diagnostics.Assert("handler.Contexts count", 2, handler.Contexts.Count());
        Assert.HasCount(2, handler.Contexts);
    }

    [TestMethod]
    public async Task FollowAsync_HeadAnswered303_StaysNoBody()
    {
        // curl -L -I --max-redirs 1, 303: HEAD /a then HEAD /next.
        ScriptedHandler handler = new(Redirect(303, Next), Ok(200, 0));

        await Follow(handler, Context(Location(), noBody: true));

        Diagnostics.Assert("handler.Contexts[1].NoBody", true, handler.Contexts[1].NoBody);
        Assert.IsTrue(handler.Contexts[1].NoBody);
    }

    [TestMethod]
    [DataRow("http://localhost:18203/next")]
    [DataRow("http://127.0.0.1:18204/next")]
    [DataRow("https://127.0.0.1:18203/next")]
    public async Task FollowAsync_OtherHostPortOrScheme_DropsCredentialsBearerAuthorizationAndCookie(string target)
    {
        // curl -L -u u:p -H "Authorization: Bearer t" -H "Cookie: a=b" -H "X-K: v", 302 to
        // localhost (or port 18204): the second request carries only "X-K: v".
        ScriptedHandler handler = new(Redirect(302, target), Ok(200, 0));
        HttpRequestOptions http = Location() with
        {
            BearerToken = "zz",
            Headers = ["Authorization: Bearer t", "cookie: a=b", "X-K: v"],
        };

        await Follow(handler, Context(http, credentials: true));

        ITransferContext second = handler.Contexts[1];
        Diagnostics.Assert("second.Credentials", null, second.Credentials);
        Assert.IsNull(second.Credentials);
        Diagnostics.Assert("second.Http!.BearerToken", null, second.Http!.BearerToken);
        Assert.IsNull(second.Http!.BearerToken);
        Diagnostics.Assert("second.Http.Headers.ToArray()", string.Join(", ", new[] { "X-K: v" }), string.Join(", ", second.Http.Headers.ToArray()));
        CollectionAssert.AreEqual(new[] { "X-K: v" }, second.Http.Headers.ToArray());
    }

    [TestMethod]
    [DataRow("http://localhost:18203/next", false, DisplayName = "other-host")]
    [DataRow("http://127.0.0.1:18203/next", true, DisplayName = "same-origin")]
    public async Task FollowAsync_HttpSignature_IsDroppedForAnotherOriginOnly(string target, bool signed)
    {
        // Upstream tests 5023 and 5024: curl 8.22.0 -L --httpsig-*, 302 to another host is sent
        // unsigned; a same-origin hop is signed again (BL-2182).
        ScriptedHandler handler = new(Redirect(302, target), Ok(200, 0));
        HttpSignatureSettings settings = new("ed25519", "00", "k", null);

        await Follow(handler, Context(Location() with { HttpSignature = settings }, credentials: false));

        HttpSignatureSettings? hopSettings = handler.Contexts[1].Http!.HttpSignature;
        Diagnostics.Assert("hop signed", signed, hopSettings is not null);
        Assert.AreEqual(signed ? settings : null, hopSettings);
    }

    [TestMethod]
    public async Task FollowAsync_OtherHostWithBlanksBeforeColon_DropsAuthorizationAndCookie()
    {
        // Upstream test2113: curl 8.22.0 -L -H "Authorization : s3cr3t", 302 to another host,
        // sends no Authorization there (BL-2163); a value with no colon is not a credential.
        ScriptedHandler handler = new(Redirect(302, "http://localhost:18203/next"), Ok(200, 0));
        HttpRequestOptions http = Location() with
        {
            Headers = ["Authorization : s3cr3t", "Cookie\t: a=b", "Authorization", "X-Authorization: v"],
        };

        await Follow(handler, Context(http, credentials: false));

        string[] expected = ["Authorization", "X-Authorization: v"];
        Diagnostics.Assert("Headers", string.Join(", ", expected), string.Join(", ", handler.Contexts[1].Http!.Headers.ToArray()));
        CollectionAssert.AreEqual(expected, handler.Contexts[1].Http!.Headers.ToArray());
    }

    [TestMethod]
    [DataRow("http://localhost:18203/next", null, true, DisplayName = "other-host")]
    [DataRow("http://127.0.0.1:18203/next", "s3cr3t", false, DisplayName = "same-origin")]
    public async Task FollowAsync_MailBearerToken_IsWithheldFromAnotherHost(string target, string? bearer, bool withheld)
    {
        // Upstream test779: --oauth2-bearer, 302 to imap://v@host; curl 8.21.0 sends no
        // AUTHENTICATE and no LOGIN there (BL-2090).
        ScriptedHandler handler = new(Redirect(302, target), Ok(200, 0));
        TransferContext first = MailContext(new MailRequestOptions { BearerToken = "s3cr3t", SaslInitialResponse = true });

        await Follow(handler, first);

        MailRequestOptions? mail = handler.Contexts[1].Mail;
        Diagnostics.Assert("mail.BearerToken", bearer, mail?.BearerToken);
        Assert.AreEqual(bearer, mail!.BearerToken);
        Assert.AreEqual(withheld, mail.BearerTokenWithheld);
        Assert.IsTrue(mail.SaslInitialResponse);
    }

    [TestMethod]
    public async Task FollowAsync_MailWithoutBearerToken_IsCarriedToAnotherHostUnchanged()
    {
        ScriptedHandler handler = new(Redirect(302, "http://localhost:18203/next"), Ok(200, 0));
        MailRequestOptions mail = new() { SaslInitialResponse = true };

        await Follow(handler, MailContext(mail));

        Assert.AreSame(mail, handler.Contexts[1].Mail);
    }

    [TestMethod]
    public async Task FollowAsync_HttpFirstUrlWithMailOptions_HopToAnotherHostKeepsAllButTheBearerToken()
    {
        // curl 8.22.0 sends AUTH PLAIN, MAIL FROM and RCPT TO after a 302 to smtp://v@host (BL-5936).
        ScriptedHandler handler = new(Redirect(302, "http://localhost:18203/next"), Ok(200, 0));
        MailRequestOptions mail = new() { LoginOptions = "AUTH=PLAIN", From = "a@b", Recipients = ["c@d"], BearerToken = "s3cr3t" };

        await Follow(handler, MailContext(mail));

        MailRequestOptions? hop = handler.Contexts[1].Mail;
        Diagnostics.Assert("hop mail", "login options, sender and recipients kept", hop?.ToString() ?? "null");
        Assert.AreEqual(mail with { BearerToken = null, BearerTokenWithheld = true }, hop);
    }

    [TestMethod]
    [DataRow("http://localhost:18203/next", true, DisplayName = "other-host")]
    [DataRow("http://127.0.0.1:18203/next", false, DisplayName = "same-origin")]
    public async Task FollowAsync_HttpBearerTokenWithoutMailOptions_MarksTheMailTokenWithheldOnAnotherHost(string target, bool withheld)
    {
        // Upstream test779: the first URL is http, so it has no mail options, yet the hop to imap must know.
        ScriptedHandler handler = new(Redirect(302, target), Ok(200, 0));

        await Follow(handler, Context(Location() with { BearerToken = "s3cr3t" }));

        MailRequestOptions? mail = handler.Contexts[1].Mail;
        Diagnostics.Assert("mail?.BearerTokenWithheld", withheld, mail?.BearerTokenWithheld ?? false);
        Assert.AreEqual(withheld, mail?.BearerTokenWithheld ?? false);
    }

    [TestMethod]
    public async Task FollowAsync_NoMailOptions_HopHasNone()
    {
        ScriptedHandler handler = new(Redirect(302, "http://localhost:18203/next"), Ok(200, 0));

        await Follow(handler, Context(Location()));

        Assert.IsNull(handler.Contexts[1].Mail);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:18203/next", true)]
    [DataRow("http://localhost:18203/next", false)]
    [DataRow("http://127.0.0.1:18204/next", false)]
    [DataRow("https://127.0.0.1:18203/next", false)]
    public async Task FollowAsync_AltSvcRoute_IsKeptOnlyForAHopToTheSameOrigin(string target, bool kept)
    {
        // The route was looked up for the first URL's origin (BL-623); another origin never dials it.
        AltSvcRoute route = new("h1", new AltSvcAlternative("h1", "127.0.0.1", 18443));
        ScriptedHandler handler = new(Redirect(302, target), Redirect(302, target), Ok(200, 0));

        await Follow(handler, Context(Location() with { AltSvcRoute = route }));

        Diagnostics.Assert("handler.Contexts[0].Http!.AltSvcRoute is the same instance", true, ReferenceEquals(route, handler.Contexts[0].Http!.AltSvcRoute));
        Assert.AreSame(route, handler.Contexts[0].Http!.AltSvcRoute);
        Diagnostics.Assert("handler.Contexts[1].Http!.AltSvcRoute", kept ? route : null, handler.Contexts[1].Http!.AltSvcRoute);
        Assert.AreEqual(kept ? route : null, handler.Contexts[1].Http!.AltSvcRoute);
        Diagnostics.Assert("handler.Contexts[2].Http!.AltSvcRoute", kept ? route : null, handler.Contexts[2].Http!.AltSvcRoute);
        Assert.AreEqual(kept ? route : null, handler.Contexts[2].Http!.AltSvcRoute);
    }

    [TestMethod]
    public async Task FollowAsync_AltSvcSelector_GivesEveryHopAfterTheFirstItsOptions()
    {
        // curl looks the alternative up again for each connection (BL-733); the selector does the lookup.
        AltSvcRoute route = new("h1", new AltSvcAlternative("h3", "127.0.0.1", 18443));
        ScriptedHandler handler = new(Redirect(302, "http://localhost:18203/next"), Ok(200, 0));
        List<CurlUrl> looked = [];
        RedirectFollower follower = new(
            new ProtocolDispatcher([handler]),
            selectHopAltSvc: (url, http) =>
            {
                looked.Add(url);
                return http with { AltSvcRoute = null, Version = HttpVersionPreference.Http11 };
            });

        Diagnostics.Arrange("first hop Alt-Svc route", route);

        await FollowLogged(follower, handler, Context(Location() with { AltSvcRoute = route, Version = HttpVersionPreference.Http3Only }), new RedirectPolicy());

        Diagnostics.Act("hosts looked up", string.Join(", ", looked.Select(url => url.Host)));

        Diagnostics.Assert("handler.Contexts[0].Http!.AltSvcRoute is the same instance", true, ReferenceEquals(route, handler.Contexts[0].Http!.AltSvcRoute));
        Assert.AreSame(route, handler.Contexts[0].Http!.AltSvcRoute);
        Diagnostics.Assert("handler.Contexts[1].Http!.AltSvcRoute", null, handler.Contexts[1].Http!.AltSvcRoute);
        Assert.IsNull(handler.Contexts[1].Http!.AltSvcRoute);
        Diagnostics.Assert("handler.Contexts[1].Http!.Version", HttpVersionPreference.Http11, handler.Contexts[1].Http!.Version);
        Assert.AreEqual(HttpVersionPreference.Http11, handler.Contexts[1].Http!.Version);
        Diagnostics.Assert("looked.Single().Host", "localhost", looked.Single().Host);
        Assert.AreEqual("localhost", looked.Single().Host);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:18203/next", false, true)]
    [DataRow("http://localhost:18203/next", true, true)]
    [DataRow("http://localhost:18203/next", false, false)]
    [DataRow("http://127.0.0.1:9/next", false, false)]
    [DataRow("https://127.0.0.1:18203/next", false, false)]
    public async Task FollowAsync_Hop_SendsCookieStringsOnlyToTheFirstOriginOrWhenLocationTrusted(string target, bool trusted, bool expected)
    {
        // curl -b test=yes -L to another host sends no Cookie (upstream test2015, BL-1846).
        ScriptedHandler handler = new(Redirect(302, target), Ok(200, 0));

        await Follow(handler, Context(Location(), url: First), new RedirectPolicy { LocationTrusted = trusted });

        Diagnostics.Assert("hop sends cookie strings", $"True, {expected}", string.Join(", ", handler.Contexts.Select(context => context.Http!.SendsCookieStrings)));
        CollectionAssert.AreEqual(new[] { true, expected }, handler.Contexts.Select(context => context.Http!.SendsCookieStrings).ToArray());
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:18203/next", false)]
    [DataRow("HTTP://127.0.0.1:80/", false)]
    [DataRow("http://localhost:18203/next", true)]
    public async Task FollowAsync_SameOriginOrLocationTrusted_KeepsCredentials(string target, bool trusted)
    {
        // curl -L --location-trusted -u u:p -H "Cookie: a=b", 302 to localhost: both kept.
        ScriptedHandler handler = new(Redirect(302, target), Ok(200, 0));
        HttpRequestOptions http = Location() with { BearerToken = "zz", Headers = ["Cookie: a=b"] };
        string first = target.StartsWith("HTTP:", StringComparison.Ordinal) ? "http://127.0.0.1/" : First;

        await Follow(handler, Context(http, credentials: true, url: first), new RedirectPolicy { LocationTrusted = trusted });

        ITransferContext second = handler.Contexts[1];
        Diagnostics.Assert("second.Credentials is not null", true, second.Credentials is not null);
        Assert.IsNotNull(second.Credentials);
        Diagnostics.Assert("second.Http!.BearerToken", "zz", second.Http!.BearerToken);
        Assert.AreEqual("zz", second.Http!.BearerToken);
        Diagnostics.Assert("second.Http.Headers.ToArray()", string.Join(", ", new[] { "Cookie: a=b" }), string.Join(", ", second.Http.Headers.ToArray()));
        CollectionAssert.AreEqual(new[] { "Cookie: a=b" }, second.Http.Headers.ToArray());
    }

    [TestMethod]
    [DataRow("http://a:b@127.0.0.1:18814/a", "a:b", "http://a:b@127.0.0.1:18814/b", false, "a:b")]
    [DataRow("http://a:b@127.0.0.1:18814/a", "a:b", "http://c:d@127.0.0.1:18814/b", false, "c:d")]
    [DataRow("http://a:b@127.0.0.1:18814/a", "a:b", "http://c:d@localhost:18814/b", false, "c:d")]
    [DataRow("http://a:b@127.0.0.1:18814/a", "a:b", "http://127.0.0.1:18814/b", false, null)]
    [DataRow("http://a:b@127.0.0.1:18814/a", "a:b", "http://localhost:18814/b", false, null)]
    [DataRow("http://a:b@127.0.0.1:18814/a", "a:b", "http://localhost:18814/b", true, null)]
    [DataRow("http://a:b@127.0.0.1:18814/a", "a:b", "http://c@127.0.0.1:18814/b", false, "c:")]
    [DataRow("http://127.0.0.1:18814/a", "q:r", "http://127.0.0.1:18814/b", false, "q:r")]
    [DataRow("http://127.0.0.1:18814/a", "q:r", "http://c:d@127.0.0.1:18814/b", false, "q:r")]
    [DataRow("http://127.0.0.1:18814/a", "q:r", "http://c:d@localhost:18814/b", false, "c:d")]
    [DataRow("http://127.0.0.1:18814/a", "q:r", "http://localhost:18814/b", false, null)]
    [DataRow("http://127.0.0.1:18814/a", "q:r", "http://c:d@localhost:18814/b", true, "q:r")]
    [DataRow("http://a:b@127.0.0.1:18814/a", "q:r", "http://c:d@127.0.0.1:18814/b", false, "q:r")]
    [DataRow("http://127.0.0.1:18814/a", null, "http://c:d@127.0.0.1:18814/b", false, "c:d")]
    public async Task FollowAsync_LocationWithUserInformation_SendsCurlsCredentials(
        string first,
        string? credentials,
        string target,
        bool trusted,
        string? expected)
    {
        // Measured (BL-814 Notes): curl -s -L [--location-trusted] [-u q:r] <first>, 302 to <target>;
        // the second request's Authorization: Basic decodes to <expected>.
        ScriptedHandler handler = new(Redirect(302, target), Ok(200, 0));

        await Follow(handler, CredentialContext(first, credentials), new RedirectPolicy { LocationTrusted = trusted });

        Diagnostics.Assert("UserAndPassword(handler.Contexts[1].Credentials)", expected, UserAndPassword(handler.Contexts[1].Credentials));
        Assert.AreEqual(expected, UserAndPassword(handler.Contexts[1].Credentials));
    }

    [TestMethod]
    [DataRow("http://a:b@127.0.0.1:18814/a", "a:x", "http://c:d@127.0.0.1:18814/b", "a:x")]
    [DataRow("http://127.0.0.1:18814/a", null, "http://c%40e:d%3Af@127.0.0.1:18814/b", "c@e:d:f")]
    [DataRow("http://127.0.0.1:18814/a", null, "http://:d@127.0.0.1:18814/b", ":d")]
    [DataRow("http://127.0.0.1:18814/a", null, "http://@127.0.0.1:18814/b", null)]
    public async Task FollowAsync_LocationUserInformation_IsDecodedAndLosesToOtherCredentials(
        string first,
        string? credentials,
        string target,
        string? expected)
    {
        // First-hop credentials that differ from the first URL's own came from -u; the hop URL's
        // user information is percent-decoded, and an empty one is none.
        ScriptedHandler handler = new(Redirect(302, target), Ok(200, 0));

        await Follow(handler, CredentialContext(first, credentials));

        Diagnostics.Assert("UserAndPassword(handler.Contexts[1].Credentials)", expected, UserAndPassword(handler.Contexts[1].Credentials));
        Assert.AreEqual(expected, UserAndPassword(handler.Contexts[1].Credentials));
    }

    [TestMethod]
    [DataRow("http://localhost:18203/b", false, "lu:lp")]
    [DataRow("http://localhost:18203/b", true, "lu:lp")]
    [DataRow("http://other:18203/b", true, null)]
    [DataRow(Next, false, null)]
    public async Task FollowAsync_CredentialSelector_GivesEveryHopAfterTheFirstItsHostsCredentials(
        string target,
        bool trusted,
        string? expected)
    {
        // curl -n -L looks the netrc file up again for each hop's host, --location-trusted or not
        // (BL-790): the selector's answer replaces the first hop's credentials, none included.
        ScriptedHandler handler = new(Redirect(302, target), Ok(200, 0));
        RedirectFollower follower = new(
            new ProtocolDispatcher([handler]),
            selectHopCredentials: (url, _) => url.Host == "localhost" ? new NetworkCredential("lu", "lp") : null);

        await FollowLogged(follower, handler, Context(Location(), credentials: true), new RedirectPolicy { LocationTrusted = trusted });

        Diagnostics.Act("hop credentials", string.Join(" -> ", handler.Contexts.Select(context => UserAndPassword(context.Credentials) ?? "(none)")));

        Diagnostics.Assert("UserAndPassword(handler.Contexts[0].Credentials)", "u:p", UserAndPassword(handler.Contexts[0].Credentials));
        Assert.AreEqual("u:p", UserAndPassword(handler.Contexts[0].Credentials));
        Diagnostics.Assert("UserAndPassword(handler.Contexts[1].Credentials)", expected, UserAndPassword(handler.Contexts[1].Credentials));
        Assert.AreEqual(expected, UserAndPassword(handler.Contexts[1].Credentials));
    }

    [TestMethod]
    public async Task FollowAsync_BackToFirstHost_SendsCredentialsAgain()
    {
        ScriptedHandler handler = new(Redirect(302, "http://localhost:18203/b"), Redirect(302, Next), Ok(200, 0));

        await Follow(handler, Context(Location(), credentials: true));

        Diagnostics.Assert("handler.Contexts[1].Credentials", null, handler.Contexts[1].Credentials);
        Assert.IsNull(handler.Contexts[1].Credentials);
        Diagnostics.Assert("handler.Contexts[2].Credentials is not null", true, handler.Contexts[2].Credentials is not null);
        Assert.IsNotNull(handler.Contexts[2].Credentials);
    }

    [TestMethod]
    [DataRow("file:///Windows/win.ini", "file")]
    [DataRow("dict://127.0.0.1:18203/x", "dict")]
    [DataRow("scp://127.0.0.1/x", "scp")]
    [DataRow("smb://h/s/f", "smb")]
    [DataRow("smbs://h/s/f", "smbs")]
    public async Task FollowAsync_SchemeNotAllowed_Exits1ProtocolDisabledInRedirect(string target, string scheme)
    {
        // Linux curl 8.18.0 (OpenSSL), measured 2026-10-01 (BL-1099 Notes): curl -sS -L with
        // Location: smb://h/s/f -> exit 1, "Protocol "smb" disabled (in redirect)"; this build has SMB.
        // curl -sS -L, Location: file:///C:/Windows/win.ini
        // -> exit 1, "curl: (1) Protocol "file" is disabled (in redirect)".
        // The file row is drive-less so it reaches the scheme check on every platform.
        ScriptedHandler handler = new(Redirect(302, target));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", $"Protocol \"{scheme}\" is disabled (in redirect)", result.ErrorMessage);
        Assert.AreEqual($"Protocol \"{scheme}\" is disabled (in redirect)", result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
        // Measured against curl 8.21.0 on 2026-10-02 (BL-1277 Notes): --proto-redir =http with
        // Location: ftp://127.0.0.1/z -> -w '%{num_redirects}|%{url_effective}' writes 1|ftp://127.0.0.1/z.
        Diagnostics.Assert("result.Report!.RedirectCount", 1, result.Report!.RedirectCount);
        Assert.AreEqual(1, result.Report!.RedirectCount);
        Diagnostics.Assert("result.Report.EffectiveUrl", target, result.Report.EffectiveUrl);
        Assert.AreEqual(target, result.Report.EffectiveUrl);
        // Measured against curl 8.21.0 on 2026-09-27 (BL-289): -w '[%{redirect_url}]' writes [].
        Diagnostics.Assert("result.Report.RedirectUrl", null, result.Report.RedirectUrl);
        Assert.IsNull(result.Report.RedirectUrl);
    }

    [TestMethod]
    [DataRow("file:///dir/x", "file")]
    [DataRow("https://127.0.0.1:48523/x", "https")]
    public async Task FollowAsync_ProtoRedirAllowsButProtoExcludes_Exits1ProtocolDisabledInRedirect(string target, string scheme)
    {
        // Measured against curl 8.21.0 on 2026-09-28 (BL-523 Notes): curl -sS -L --proto =http
        // --proto-redir =http,dict with Location: dict://... -> exit 1, "Protocol "dict" is disabled
        // (in redirect)"; --proto -https alone refuses a redirect to https the same way.
        ScriptedHandler handler = new(Redirect(302, target));
        RedirectPolicy policy = new()
        {
            AllowedSchemes = new HashSet<string>(["http", "https", "file"]),
            AllowedTransferSchemes = new HashSet<string>(["http"]),
        };

        TransferResult result = await Follow(handler, Context(Location()), policy);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", $"Protocol \"{scheme}\" is disabled (in redirect)", result.ErrorMessage);
        Assert.AreEqual($"Protocol \"{scheme}\" is disabled (in redirect)", result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
    }

    [TestMethod]
    public async Task FollowAsync_ProtoRedirExcludesFile_Exits1ProtocolDisabledInRedirect()
    {
        // curl -sS -L --proto-redir =http,dict, Location: file:///dir/x -> exit 1,
        // "Protocol "file" is disabled (in redirect)" (BL-523 Notes).
        ScriptedHandler handler = new(Redirect(302, "file:///dir/x"));
        RedirectPolicy policy = new() { AllowedSchemes = new HashSet<string>(["http", "dict"]) };

        TransferResult result = await Follow(handler, Context(Location()), policy);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", "Protocol \"file\" is disabled (in redirect)", result.ErrorMessage);
        Assert.AreEqual("Protocol \"file\" is disabled (in redirect)", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("http://u@127.0.0.1:18626/x")]
    [DataRow("http://u:p@127.0.0.1:18626/x")]
    [DataRow("http://:p@127.0.0.1:18626/x")]
    [DataRow("http://@127.0.0.1:18626/x")]
    public async Task FollowAsync_DisallowUserInUrlAndTargetHasUser_Exits67AfterCountingTheRedirect(string target)
    {
        // Measured against curl 8.21.0 on 2026-09-29 (BL-626 Notes): curl -sS -L --disallow-username-in-url
        // -w '[%{num_redirects}|%{url_effective}|%{redirect_url}|%{http_code}]', Location: http://u:p@...
        // -> exit 67, "URL rejected: Credentials was passed in the URL when prohibited",
        // [1|http://u:p@127.0.0.1:18626/x||302], and no second connection.
        ScriptedHandler handler = new(Redirect(302, target));

        TransferResult result = await Follow(handler, Context(Location()), new RedirectPolicy { DisallowsUserInUrl = true });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", RedirectFollower.CredentialsInUrlMessage, result.ErrorMessage);
        Assert.AreEqual(RedirectFollower.CredentialsInUrlMessage, result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
        Diagnostics.Assert("result.Report!.ResponseCode", 302, result.Report!.ResponseCode);
        Assert.AreEqual(302, result.Report!.ResponseCode);
        Diagnostics.Assert("result.Report.RedirectCount", 1, result.Report.RedirectCount);
        Assert.AreEqual(1, result.Report.RedirectCount);
        Diagnostics.Assert("result.Report.EffectiveUrl", target, result.Report.EffectiveUrl);
        Assert.AreEqual(target, result.Report.EffectiveUrl);
        Diagnostics.Assert("result.Report.RedirectUrl", null, result.Report.RedirectUrl);
        Assert.IsNull(result.Report.RedirectUrl);
    }

    [TestMethod]
    public async Task FollowAsync_DisallowUserInUrlAndTargetHasNoUser_FollowsTheRedirect()
    {
        ScriptedHandler handler = new(Redirect(302, Next), Ok(200, 0));

        TransferResult result = await Follow(handler, Context(Location()), new RedirectPolicy { DisallowsUserInUrl = true });

        Diagnostics.Assert("result.IsSuccess", true, result.IsSuccess);
        Assert.IsTrue(result.IsSuccess);
        Diagnostics.Assert("handler.Contexts count", 2, handler.Contexts.Count());
        Assert.HasCount(2, handler.Contexts);
    }

    [TestMethod]
    public async Task FollowAsync_UserInUrlAllowed_FollowsARedirectWithAUser()
    {
        ScriptedHandler handler = new(Redirect(302, "http://u@127.0.0.1:18626/x"), Ok(200, 0));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.IsSuccess", true, result.IsSuccess);
        Assert.IsTrue(result.IsSuccess);
        Diagnostics.Assert("handler.Contexts count", 2, handler.Contexts.Count());
        Assert.HasCount(2, handler.Contexts);
    }

    [TestMethod]
    public async Task FollowAsync_ProtoRedirAndProtoAllowDict_FollowsTheRedirectToDict()
    {
        // curl -sS -L --proto-redir =http,dict, Location: dict://127.0.0.1:48523/x -> the dict
        // request is sent and curl exits 0 (BL-523 Notes).
        ScriptedHandler handler = new(Redirect(302, "dict://127.0.0.1:48523/x"), Ok(200, 0));
        RedirectPolicy policy = new()
        {
            AllowedSchemes = new HashSet<string>(["http", "dict"]),
            AllowedTransferSchemes = new HashSet<string>(["http", "dict"]),
        };

        TransferResult result = await Follow(handler, Context(Location()), policy);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("handler.Contexts[1].Url.OriginalString", "dict://127.0.0.1:48523/x", handler.Contexts[1].Url.OriginalString);
        Assert.AreEqual("dict://127.0.0.1:48523/x", handler.Contexts[1].Url.OriginalString);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task FollowAsync_FirstUrlSchemeProtoExcludes_Exits1ProtocolDisabledBeforeAnyRequest(bool location)
    {
        // curl -sS --proto =https http://127.0.0.1:48523/ -> exit 1, "Protocol "http" is disabled",
        // and no connection is opened, with or without -L (BL-523 Notes).
        ScriptedHandler handler = new(Ok(200, 0));
        RedirectPolicy policy = new() { AllowedTransferSchemes = new HashSet<string>(["https"]) };
        HttpRequestOptions http = location ? Location() : new HttpRequestOptions();

        TransferResult result = await Follow(handler, Context(http), policy);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", "Protocol \"http\" is disabled", result.ErrorMessage);
        Assert.AreEqual("Protocol \"http\" is disabled", result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", 0, handler.Contexts.Count());
        Assert.IsEmpty(handler.Contexts);
    }

    [TestMethod]
    [DataRow("foo://127.0.0.1/x")]
    [DataRow("ipfs://abc/x")]
    public async Task FollowAsync_SchemeCurlCannotParse_Exits1RedirectTargetCouldNotBeParsed(string target)
    {
        // curl -sS -L, Location: foo://127.0.0.1/x -> exit 1,
        // "curl: (1) The redirect target URL could not be parsed: Unsupported URL scheme".
        ScriptedHandler handler = new(Redirect(302, target));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", "The redirect target URL could not be parsed: Unsupported URL scheme", result.ErrorMessage);
        Assert.AreEqual("The redirect target URL could not be parsed: Unsupported URL scheme", result.ErrorMessage);
        // Measured against curl 8.21.0 (BL-289): -w '[%{redirect_url}]' writes [].
        Diagnostics.Assert("result.Report!.RedirectUrl", null, result.Report!.RedirectUrl);
        Assert.IsNull(result.Report!.RedirectUrl);
        // Measured against curl 8.21.0 on 2026-10-02 (BL-1277 Notes): Location: foo://h/z ->
        // -w '%{num_redirects}|%{url_effective}' writes 1 and the first URL.
        Diagnostics.Assert("result.Report.RedirectCount", 1, result.Report.RedirectCount);
        Assert.AreEqual(1, result.Report.RedirectCount);
        Diagnostics.Assert("result.Report.EffectiveUrl", null, result.Report.EffectiveUrl);
        Assert.IsNull(result.Report.EffectiveUrl);
    }

    [TestMethod]
    [DataRow("http://[bad", "Bad IPv6 address")]
    [DataRow("http://user@[::1/x", "Bad IPv6 address")]
    [DataRow("http://%zz/", "Bad hostname")]
    [DataRow("http://a:99999/", "Port number was not a decimal number between 0 and 65535")]
    [DataRow("http://a:9x?q", "Port number was not a decimal number between 0 and 65535")]
    public async Task FollowAsync_RedirectUrlThatDoesNotParse_Exits3RedirectTargetCouldNotBeParsed(string target, string reason)
    {
        // Measured against curl 8.21.0 on 2026-09-26: curl -sS -L, Location: http://[bad -> exit 3,
        // "curl: (3) The redirect target URL could not be parsed: Bad IPv6 address"; http://%zz/ gives
        // "Bad hostname" and http://a:99999/ the port reason.
        ScriptedHandler handler = new(Redirect(302, target));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", $"The redirect target URL could not be parsed: {reason}", result.ErrorMessage);
        Assert.AreEqual($"The redirect target URL could not be parsed: {reason}", result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
        // Measured against curl 8.21.0 on 2026-10-02 (AF-0021, BL-1277 Notes): Location:
        // http://127.0.0.1:x/z -> -w '%{num_redirects}|%{url_effective}' writes 1 and the first URL.
        Diagnostics.Assert("result.Report!.RedirectCount", 1, result.Report!.RedirectCount);
        Assert.AreEqual(1, result.Report!.RedirectCount);
        Diagnostics.Assert("result.Report.EffectiveUrl", null, result.Report.EffectiveUrl);
        Assert.IsNull(result.Report.EffectiveUrl);
        // Measured against curl 8.21.0 (BL-289): -w '[%{redirect_url}]' writes [].
        Diagnostics.Assert("result.Report.RedirectUrl", null, result.Report.RedirectUrl);
        Assert.IsNull(result.Report.RedirectUrl);
    }

    [TestMethod]
    public async Task FollowAsync_RedirectUrlThatDoesNotParseBeyondTheLimit_Exits47()
    {
        // curl -sS -L --max-redirs 0, Location: http://[bad -> exit 47, "Maximum (0) redirects followed".
        ScriptedHandler handler = new(Redirect(302, "http://[bad"));

        TransferResult result = await Follow(handler, Context(Location()), new RedirectPolicy { MaxRedirects = 0 });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.TooManyRedirects, result.ExitCode);
        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
        // Measured against curl 8.21.0 (BL-289): the limit refusal keeps it, [http://[bad].
        Diagnostics.Assert("result.Report!.RedirectUrl", "http://[bad", result.Report!.RedirectUrl);
        Assert.AreEqual("http://[bad", result.Report!.RedirectUrl);
    }

    [TestMethod]
    [DataRow("https://127.0.0.1/x")]
    [DataRow("ftp://127.0.0.1/x")]
    [DataRow("ftps://127.0.0.1/x")]
    public async Task FollowAsync_DefaultAllowedScheme_IsFollowed(string target)
    {
        ScriptedHandler handler = new(Redirect(302, target), Ok(226, 0));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("handler.Contexts[1].Url.OriginalString", target, handler.Contexts[1].Url.OriginalString);
        Assert.AreEqual(target, handler.Contexts[1].Url.OriginalString);
    }

    [TestMethod]
    public async Task FollowAsync_AllowedSchemesGiven_FollowsOnlyThose()
    {
        ScriptedHandler handler = new(Redirect(302, "file:///x"), Ok(0, 0));
        RedirectPolicy policy = new() { AllowedSchemes = new HashSet<string>(["file"]) };

        TransferResult result = await Follow(handler, Context(Location()), policy);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("handler.Contexts count", 2, handler.Contexts.Count());
        Assert.HasCount(2, handler.Contexts);
    }

    [TestMethod]
    [DataRow(200)]
    [DataRow(299)]
    [DataRow(400)]
    public async Task FollowAsync_LocationOnNon3xx_IsNotFollowed(int status)
    {
        ScriptedHandler handler = new(Redirect(status, Next));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
    }

    [TestMethod]
    public async Task FollowAsync_3xxWithoutLocation_IsNotFollowed()
    {
        ScriptedHandler handler = new(Ok(304, 0));

        await Follow(handler, Context(Location()));

        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
    }

    [TestMethod]
    public async Task FollowAsync_FailedHopWithLocation_ReturnsFailureMerged()
    {
        TransferResult failed = TransferResult.Failure(CurlExitCode.PartialFile, "boom", 4) with
        {
            Report = new TransferReport { ResponseCode = 302, RedirectUrl = Next },
        };
        ScriptedHandler handler = new(Redirect(302, "http://127.0.0.1:18203/b"), failed);

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", "boom", result.ErrorMessage);
        Assert.AreEqual("boom", result.ErrorMessage);
        Diagnostics.Assert("result.Report!.RedirectCount", 1, result.Report!.RedirectCount);
        Assert.AreEqual(1, result.Report!.RedirectCount);
        Diagnostics.Assert("result.Report.EffectiveUrl", "http://127.0.0.1:18203/b", result.Report.EffectiveUrl);
        Assert.AreEqual("http://127.0.0.1:18203/b", result.Report.EffectiveUrl);
    }

    [TestMethod]
    public async Task FollowAsync_HopWithoutReport_MergesToEmptyReport()
    {
        ScriptedHandler handler = new(TransferResult.Success(7));

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.BytesTransferred", 7, result.BytesTransferred);
        Assert.AreEqual(7, result.BytesTransferred);
        Diagnostics.Assert("result.Report!.RedirectCount", 0, result.Report!.RedirectCount);
        Assert.AreEqual(0, result.Report!.RedirectCount);
        Diagnostics.Assert("result.Report.Timings", null, result.Report.Timings);
        Assert.IsNull(result.Report.Timings);
    }

    [TestMethod]
    public async Task FollowAsync_ThreeHops_SumsHeaderRequestAndConnectionCountsKeepsLastDownloadSize()
    {
        ScriptedHandler handler = new(
            Redirect(301, "http://127.0.0.1:18203/b", headerSize: 10, requestSize: 20, connections: 1, download: 3),
            Redirect(301, Next, headerSize: 100, requestSize: 200, connections: 0, download: 4),
            Ok(200, 5) with { Report = new TransferReport { ResponseCode = 200, HeaderSize = 1000, RequestSize = 2000, ConnectionCount = 1, DownloadSize = 5 } });

        TransferResult result = await Follow(handler, Context(Location()));

        Diagnostics.Assert("result.Report!.HeaderSize", 1110, result.Report!.HeaderSize);
        Assert.AreEqual(1110, result.Report!.HeaderSize);
        Diagnostics.Assert("result.Report.RequestSize", 2220, result.Report.RequestSize);
        Assert.AreEqual(2220, result.Report.RequestSize);
        Diagnostics.Assert("result.Report.ConnectionCount", 2, result.Report.ConnectionCount);
        Assert.AreEqual(2, result.Report.ConnectionCount);
        Diagnostics.Assert("result.Report.DownloadSize", 5, result.Report.DownloadSize);
        Assert.AreEqual(5, result.Report.DownloadSize);
    }

    [TestMethod]
    public async Task FollowAsync_ThreeHops_KeepsEarlierHopsHeadersInOrderAndTheLastAsResponseHeaders()
    {
        // Upstream test764's -w %header{this:all:***} reads every hop's headers (BL-2267).
        TransferResult first = Redirect(301, "http://127.0.0.1:18203/b");
        TransferResult second = Redirect(302, Next);
        ScriptedHandler handler = new(
            first with { Report = first.Report! with { ResponseHeaders = [new("This", "one"), new("This", "two")] } },
            second with { Report = second.Report! with { ResponseHeaders = [new("Location", Next)] } },
            Ok(200, 5) with { Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("This", "three")] } });

        TransferResult result = await Follow(handler, Context(Location()));

        string earlier = string.Join("|", result.Report!.EarlierResponseHeaders.Select(header => header.Key + ": " + header.Value));
        Diagnostics.Assert("result.Report.EarlierResponseHeaders", "This: one|This: two|Location: " + Next, earlier);
        Assert.AreEqual("This: one|This: two|Location: " + Next, earlier);
        Diagnostics.Assert("result.Report.ResponseHeaders.Count", 1, result.Report.ResponseHeaders.Count);
        Assert.AreEqual("three", result.Report.ResponseHeaders.Single().Value);
    }

    [TestMethod]
    public async Task FollowAsync_TimedHops_MeasuresFromFirstStartAndReportsRedirectDuration()
    {
        MillisecondTimeProvider clock = new();
        ScriptedHandler handler = new(
            Timed(Redirect(302, "http://127.0.0.1:18203/b"), started: 1000, completed: 1100),
            Timed(Redirect(302, Next), started: 1150, completed: 1300),
            Timed(Ok(200, 0), started: 1400, completed: 1750));

        TransferResult result = await Follow(handler, Context(Location(), timeProvider: clock));

        TransferTimings timings = result.Report!.Timings!;
        Diagnostics.Assert("timings.Started", 1000, timings.Started);
        Assert.AreEqual(1000, timings.Started);
        Diagnostics.Assert("timings.Completed", 1750, timings.Completed);
        Assert.AreEqual(1750, timings.Completed);
        Diagnostics.Assert("timings.RedirectDuration", TimeSpan.FromMilliseconds(400), timings.RedirectDuration);
        Assert.AreEqual(TimeSpan.FromMilliseconds(400), timings.RedirectDuration);
    }

    [TestMethod]
    public async Task FollowAsync_TimedHops_AddsEachHopsTimeToFirstByte()
    {
        MillisecondTimeProvider clock = new();
        TransferResult first = Redirect(302, Next);
        TransferResult last = Ok(200, 0);
        ScriptedHandler handler = new(
            first with { Report = first.Report! with { Timings = new TransferTimings(1000, null, null, null, 1200, 1300) } },
            last with { Report = last.Report! with { Timings = new TransferTimings(1500, null, null, null, 1600, 1700) } });

        TransferResult result = await Follow(handler, Context(Location(), timeProvider: clock));

        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(1000, timings.Started);
        Assert.AreEqual(1300, timings.FirstByteReceived);
        Assert.AreEqual(TimeSpan.FromMilliseconds(500), timings.RedirectDuration);
    }

    [TestMethod]
    public async Task FollowAsync_OnlyLastHopTimed_ReportsZeroRedirectDuration()
    {
        MillisecondTimeProvider clock = new();
        ScriptedHandler handler = new(Redirect(302, Next), Timed(Ok(200, 0), started: 1400, completed: 1750));

        TransferResult result = await Follow(handler, Context(Location(), timeProvider: clock));

        Diagnostics.Assert("result.Report!.Timings!.Started", 1400, result.Report!.Timings!.Started);
        Assert.AreEqual(1400, result.Report!.Timings!.Started);
        Diagnostics.Assert("result.Report.Timings.RedirectDuration", TimeSpan.Zero, result.Report.Timings.RedirectDuration);
        Assert.AreEqual(TimeSpan.Zero, result.Report.Timings.RedirectDuration);
    }

    [TestMethod]
    public async Task FollowAsync_FirstHopPathAsIs_SecondHopKeepsPathAsIs()
    {
        ScriptedHandler handler = new(Redirect(302, Next), Ok(200, 0));
        TransferContext first = new()
        {
            Url = CurlUrl.Parse(First),
            Output = Stream.Null,
            PathAsIs = true,
            Http = Location(),
        };

        await Follow(handler, first);

        Diagnostics.Assert("handler.Contexts[1].PathAsIs", true, handler.Contexts[1].PathAsIs);
        Assert.IsTrue(handler.Contexts[1].PathAsIs);
    }

    [TestMethod]
    public async Task FollowAsync_MaxTimeRunsOutOnTheSecondHop_EndsTheChainWithExit28AtMaxTimeSinceTheFirstRequest()
    {
        // curl -sS -L -m 2 against a first hop that answers 302 after 1.5 s and a second hop
        // that never answers: curl: (28) Operation timed out after 2006 milliseconds with 0
        // bytes received, %{num_redirects} 1 (BL-299 Notes).
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        ClockedHandler handler = new(TimeSpan.FromMilliseconds(1500), Redirect(302, Next));
        TransferContext limited = new()
        {
            Url = CurlUrl.Parse(First),
            Output = Stream.Null,
            Http = Location(),
            MaxTime = TimeSpan.FromSeconds(2),
            TimeProvider = time,
        };

        TransferResult result = await Follow(handler, limited);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", "Operation timed out after 2000 milliseconds with 0 bytes received", result.ErrorMessage);
        Assert.AreEqual("Operation timed out after 2000 milliseconds with 0 bytes received", result.ErrorMessage);
        Diagnostics.Assert("result.Report!.RedirectCount", 1, result.Report!.RedirectCount);
        Assert.AreEqual(1, result.Report!.RedirectCount);
        Diagnostics.Assert("TimeSpan.FromTicks(time.GetTimestamp())", TimeSpan.FromSeconds(2), TimeSpan.FromTicks(time.GetTimestamp()));
        Assert.AreEqual(TimeSpan.FromSeconds(2), TimeSpan.FromTicks(time.GetTimestamp()));
        Diagnostics.Assert("time.Waits.ToArray()", string.Join(", ", new[] { TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(500) }), string.Join(", ", time.Waits.ToArray()));
        CollectionAssert.AreEqual(new[] { TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(500) }, time.Waits.ToArray());
    }

    [TestMethod]
    public async Task FollowAsync_NextHop_CarriesTheChainStartAsOperationStarted()
    {
        ScriptedHandler handler = new(Redirect(302, "http://127.0.0.1:18203/b"), Redirect(302, Next), Ok(200, 0));
        TransferContext first = Context(Location(), timeProvider: new MillisecondTimeProvider());

        await Follow(handler, first);

        Diagnostics.Assert("handler.Contexts[0].OperationStarted", null, handler.Contexts[0].OperationStarted);
        Assert.IsNull(handler.Contexts[0].OperationStarted);
        Diagnostics.Assert("handler.Contexts[1].OperationStarted is not null", true, handler.Contexts[1].OperationStarted is not null);
        Assert.IsNotNull(handler.Contexts[1].OperationStarted);
        Diagnostics.Assert("handler.Contexts[2].OperationStarted", handler.Contexts[1].OperationStarted, handler.Contexts[2].OperationStarted);
        Assert.AreEqual(handler.Contexts[1].OperationStarted, handler.Contexts[2].OperationStarted);
    }

    [TestMethod]
    public async Task FollowAsync_OperationAlreadyStarted_NextHopKeepsThatStart()
    {
        ScriptedHandler handler = new(Redirect(302, Next), Ok(200, 0));
        TransferContext first = new()
        {
            Url = CurlUrl.Parse(First),
            Output = Stream.Null,
            Http = Location(),
            OperationStarted = 42,
        };

        await Follow(handler, first);

        Diagnostics.Assert("handler.Contexts[1].OperationStarted", 42L, handler.Contexts[1].OperationStarted);
        Assert.AreEqual(42L, handler.Contexts[1].OperationStarted);
    }

    [TestMethod]
    public async Task FollowAsync_NextHop_CarriesEveryOtherOptionUnchanged()
    {
        ScriptedHandler handler = new(Redirect(307, Next), Ok(200, 0));
        using CancellationTokenSource cancellation = new();
        MemoryStream output = new();
        MemoryStream headers = new();
        TransferContext first = new()
        {
            Url = CurlUrl.Parse(First),
            Output = output,
            ResumeFrom = 4,
            Range = ByteRange.Bounded(1, 2),
            RangeText = "1-2,5-6",
            MaxFileSize = 99,
            NoBody = true,
            TimeCondition = new TimeCondition(DateTimeOffset.UnixEpoch, TimeConditionKind.IfModifiedSince),
            HeaderOutput = headers,
            TelnetOptions = ["TTYPE=vt100"],
            TftpBlockSize = 1024,
            TftpNoOptions = true,
            ConvertLineEndings = true,
            CreateFileMode = UnixFileMode.UserRead,
            ConnectTimeout = TimeSpan.FromSeconds(3),
            MaxTime = TimeSpan.FromSeconds(9),
            Http = Location(),
            TimeProvider = new MillisecondTimeProvider(),
            CancellationToken = cancellation.Token,
        };

        await Follow(handler, first);

        ITransferContext second = handler.Contexts[1];
        Diagnostics.Assert("second.Output is the same instance", true, ReferenceEquals(output, second.Output));
        Assert.AreSame(output, second.Output);
        Diagnostics.Assert("second.ResumeFrom", first.ResumeFrom, second.ResumeFrom);
        Assert.AreEqual(first.ResumeFrom, second.ResumeFrom);
        Diagnostics.Assert("second.Range", first.Range, second.Range);
        Assert.AreEqual(first.Range, second.Range);
        Diagnostics.Assert("second.RangeText", first.RangeText, second.RangeText);
        Assert.AreEqual(first.RangeText, second.RangeText);
        Diagnostics.Assert("second.MaxFileSize", first.MaxFileSize, second.MaxFileSize);
        Assert.AreEqual(first.MaxFileSize, second.MaxFileSize);
        Diagnostics.Assert("second.NoBody", true, second.NoBody);
        Assert.IsTrue(second.NoBody);
        Diagnostics.Assert("second.TimeCondition", first.TimeCondition, second.TimeCondition);
        Assert.AreEqual(first.TimeCondition, second.TimeCondition);
        Diagnostics.Assert("second.HeaderOutput is the same instance", true, ReferenceEquals(headers, second.HeaderOutput));
        Assert.AreSame(headers, second.HeaderOutput);
        Diagnostics.Assert("second.TelnetOptions is the same instance", true, ReferenceEquals(first.TelnetOptions, second.TelnetOptions));
        Assert.AreSame(first.TelnetOptions, second.TelnetOptions);
        Diagnostics.Assert("second.TftpBlockSize", first.TftpBlockSize, second.TftpBlockSize);
        Assert.AreEqual(first.TftpBlockSize, second.TftpBlockSize);
        Diagnostics.Assert("second.TftpNoOptions", true, second.TftpNoOptions);
        Assert.IsTrue(second.TftpNoOptions);
        Diagnostics.Assert("second.ConvertLineEndings", true, second.ConvertLineEndings);
        Assert.IsTrue(second.ConvertLineEndings);
        Diagnostics.Assert("second.CreateFileMode", first.CreateFileMode, second.CreateFileMode);
        Assert.AreEqual(first.CreateFileMode, second.CreateFileMode);
        Diagnostics.Assert("second.ConnectTimeout", first.ConnectTimeout, second.ConnectTimeout);
        Assert.AreEqual(first.ConnectTimeout, second.ConnectTimeout);
        Diagnostics.Assert("second.MaxTime", first.MaxTime, second.MaxTime);
        Assert.AreEqual(first.MaxTime, second.MaxTime);
        Diagnostics.Assert("second.Http", first.Http with { RedirectsFollowed = 1 }, second.Http);
        Assert.AreEqual(first.Http with { RedirectsFollowed = 1 }, second.Http);
        Diagnostics.Assert("second.TimeProvider is the same instance", true, ReferenceEquals(first.TimeProvider, second.TimeProvider));
        Assert.AreSame(first.TimeProvider, second.TimeProvider);
        Diagnostics.Assert("second.CancellationToken", first.CancellationToken, second.CancellationToken);
        Assert.AreEqual(first.CancellationToken, second.CancellationToken);
    }

    [TestMethod]
    public async Task FollowAsync_NextHop_ReportsToTheFirstHopsProgressSink()
    {
        ScriptedHandler handler = new(Redirect(302, Next), Ok(200, 0));
        RecordingTransferProgress progress = new();
        TransferContext first = new()
        {
            Url = CurlUrl.Parse(First),
            Output = Stream.Null,
            Http = Location(),
            Progress = progress,
        };

        await Follow(handler, first);

        Diagnostics.Assert("handler.Contexts count", 2, handler.Contexts.Count());
        Assert.HasCount(2, handler.Contexts);
        Diagnostics.Assert("handler.Contexts[1].Progress is the same instance", true, ReferenceEquals(progress, handler.Contexts[1].Progress));
        Assert.AreSame(progress, handler.Contexts[1].Progress);
    }

    [TestMethod]
    public async Task FollowAsync_NextHop_ReportsToTheFirstHopsEventSink()
    {
        ScriptedHandler handler = new(Redirect(302, Next), Ok(200, 0));
        IgnoringTransferEvents events = new();
        TransferContext first = new()
        {
            Url = CurlUrl.Parse(First),
            Output = Stream.Null,
            Http = Location(),
            Events = events,
        };

        await Follow(handler, first);

        Diagnostics.Assert("handler.Contexts count", 2, handler.Contexts.Count());
        Assert.HasCount(2, handler.Contexts);
        Diagnostics.Assert("handler.Contexts[1].Events is the same instance", true, ReferenceEquals(events, handler.Contexts[1].Events));
        Assert.AreSame(events, handler.Contexts[1].Events);
    }

    [TestMethod]
    public async Task FollowAsync_NoHopProxySelector_EveryHopKeepsTheFirstUrlsProxy()
    {
        ProxyEndpoint socks = new(ProxyKind.Socks5, "127.0.0.1", 1080, null);
        ProxyEndpoint forward = new(ProxyKind.Http, "127.0.0.1", 3128, null);
        ScriptedHandler handler = new(Redirect(302, Next), Ok(200, 0));
        TransferContext first = new()
        {
            Url = CurlUrl.Parse(First),
            Output = Stream.Null,
            Proxy = socks,
            Http = Location() with { ForwardProxy = forward },
        };

        await Follow(handler, first);

        Diagnostics.Assert("handler.Contexts[1].Proxy is the same instance", true, ReferenceEquals(socks, handler.Contexts[1].Proxy));
        Assert.AreSame(socks, handler.Contexts[1].Proxy);
        Diagnostics.Assert("handler.Contexts[1].Http!.ForwardProxy is the same instance", true, ReferenceEquals(forward, handler.Contexts[1].Http!.ForwardProxy));
        Assert.AreSame(forward, handler.Contexts[1].Http!.ForwardProxy);
    }

    [TestMethod]
    public async Task FollowAsync_HopProxySelector_ChoosesEachHopsProxyFromItsOwnUrl()
    {
        ProxyEndpoint first = new(ProxyKind.Http, "127.0.0.1", 3128, null);
        ProxyEndpoint third = new(ProxyKind.Socks5, "127.0.0.1", 1080, null);
        Dictionary<string, ProxyEndpoint?> proxies = new() { ["http://b.test/"] = null, ["https://c.test/"] = third };
        List<string> asked = [];
        ScriptedHandler handler = new(Redirect(302, "http://b.test/"), Redirect(302, "https://c.test/"), Ok(200, 0));
        HopProxySelector selector = (CurlUrl url, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
        {
            asked.Add(url.OriginalString);
            proxy = proxies[url.OriginalString];
            failure = null;
            return true;
        };

        TransferResult result = await FollowWith(selector, handler, Context(Location() with { ForwardProxy = first }));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("asked", string.Join(", ", new[] { "http://b.test/", "https://c.test/" }), string.Join(", ", asked));
        CollectionAssert.AreEqual(new[] { "http://b.test/", "https://c.test/" }, asked);
        Diagnostics.Assert("handler.Contexts[1].Proxy", null, handler.Contexts[1].Proxy);
        Assert.IsNull(handler.Contexts[1].Proxy);
        Diagnostics.Assert("handler.Contexts[1].Http!.ForwardProxy", null, handler.Contexts[1].Http!.ForwardProxy);
        Assert.IsNull(handler.Contexts[1].Http!.ForwardProxy);
        Diagnostics.Assert("handler.Contexts[2].Proxy is the same instance", true, ReferenceEquals(third, handler.Contexts[2].Proxy));
        Assert.AreSame(third, handler.Contexts[2].Proxy);
        // Another host: the tunnel proxy is the selected one, told to withhold credential CONNECT headers (STD-302).
        Diagnostics.Assert("handler.Contexts[2].Http!.ForwardProxy", third with { WithholdsCredentialConnectHeaders = true }, handler.Contexts[2].Http!.ForwardProxy);
        Assert.AreEqual(third with { WithholdsCredentialConnectHeaders = true }, handler.Contexts[2].Http!.ForwardProxy);
    }

    [TestMethod]
    public async Task FollowAsync_HopProxySelectorFails_EndsTheChainWithItsFailure()
    {
        TransferResult refused = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "bad proxy");
        ScriptedHandler handler = new(Redirect(302, Next), Ok(200, 0));
        HopProxySelector selector = (CurlUrl url, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
        {
            proxy = null;
            failure = refused;
            return false;
        };

        TransferResult result = await FollowWith(selector, handler, Context(Location()));

        Diagnostics.Assert("result.ExitCode", CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", "bad proxy", result.ErrorMessage);
        Assert.AreEqual("bad proxy", result.ErrorMessage);
        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
        Diagnostics.Assert("result.Report!.RedirectCount", 0, result.Report!.RedirectCount);
        Assert.AreEqual(0, result.Report!.RedirectCount);
    }

    private static HttpRequestOptions Location() => new() { FollowRedirects = true };

    private static TransferContext Context(
        HttpRequestOptions http,
        bool postData = false,
        bool upload = false,
        bool noBody = false,
        bool credentials = false,
        string url = First,
        TimeProvider? timeProvider = null,
        Stream? uploadStream = null) =>
        new()
        {
            Url = CurlUrl.Parse(url),
            Output = Stream.Null,
            Http = http,
            PostData = postData ? new byte[] { 1 } : null,
            Upload = upload ? new MemoryStream([1, 2, 3]) : uploadStream,
            NoBody = noBody,
            Credentials = credentials ? new NetworkCredential("u", "p") : null,
            TimeProvider = timeProvider ?? TimeProvider.System,
        };

    private static TransferContext CredentialContext(string url, string? credentials) =>
        new()
        {
            Url = CurlUrl.Parse(url),
            Output = Stream.Null,
            Http = Location(),
            Credentials = credentials is null ? null : new NetworkCredential(credentials.Split(':')[0], credentials.Split(':')[1]),
            TimeProvider = TimeProvider.System,
        };

    private static TransferContext MailContext(MailRequestOptions mail) =>
        new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18203/page/779"),
            Output = Stream.Null,
            Http = Location(),
            Mail = mail,
            TimeProvider = TimeProvider.System,
        };

    private static string? UserAndPassword(NetworkCredential? credentials) =>
        credentials is null ? null : $"{credentials.UserName}:{credentials.Password}";

    private Task<TransferResult> Follow(IProtocolHandler handler, ITransferContext context, RedirectPolicy? policy = null) =>
        FollowLogged(new RedirectFollower(new ProtocolDispatcher([handler])), handler, context, policy ?? new RedirectPolicy());

    /// <summary>
    /// Follows <paramref name="context" /> and writes the first request and policy as ARRANGE
    /// lines and the result and the chain of requests the handler saw as ACT lines.
    /// </summary>
    private async Task<TransferResult> FollowLogged(RedirectFollower follower, IProtocolHandler handler, ITransferContext context, RedirectPolicy policy)
    {
        WriteArrange(context, policy, handler);

        TransferResult result = await follower.FollowAsync(context, policy);

        WriteAct(result, handler);
        return result;
    }

    private void WriteArrange(ITransferContext context, RedirectPolicy policy, IProtocolHandler handler)
    {
        Diagnostics.Arrange("first request", DescribeRequest(context));
        Diagnostics.Arrange(
            "policy",
            string.Create(
                CultureInfo.InvariantCulture,
                $"max redirects {policy.MaxRedirects}, post301/302/303 {policy.KeepPostOn301}/{policy.KeepPostOn302}/{policy.KeepPostOn303}, location trusted {policy.LocationTrusted}, drops custom method {policy.DropsCustomMethodOnSwitchToGet}, disallows user {policy.DisallowsUserInUrl}, redirect schemes {string.Join(",", policy.AllowedSchemes.Order(StringComparer.Ordinal))}"));
        if (handler is ScriptedHandler scripted)
        {
            Diagnostics.Arrange("scripted responses", scripted.DescribeScript());
        }
    }

    private void WriteAct(TransferResult result, IProtocolHandler handler)
    {
        Diagnostics.Act("exit code", result.ExitCode);
        Diagnostics.Act("error", result.ErrorMessage);
        Diagnostics.Act(
            "report",
            result.Report is not { } report
                ? "(none)"
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"response code {report.ResponseCode}, redirects {report.RedirectCount}, effective URL {report.EffectiveUrl}, redirect URL {report.RedirectUrl}"));
        if (handler is ScriptedHandler scripted)
        {
            Diagnostics.Act("redirect chain", string.Join(" -> ", scripted.Contexts.Select(DescribeRequest)));
        }
    }

    private static string DescribeRequest(ITransferContext context) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{context.Url.OriginalString} [method {context.Http?.CustomMethod ?? "-"}, body {context.Http?.Body?.GetType().Name ?? "-"}, upload {context.Upload is not null}, no body {context.NoBody}, credentials {context.Credentials is not null}]");

    private async Task<TransferResult> FollowNonSeekableBody(int status, bool? runsOnWindows)
    {
        ScriptedHandler handler = new(Redirect(status, Next), Ok(200, 0));
        StreamBody body = new(new NonSeekableStream([1, 2, 3]), null, "multipart/form-data; boundary=b");
        Diagnostics.Arrange("runs on Windows", runsOnWindows?.ToString() ?? "(platform default)");

        TransferResult result = await FollowLogged(
            new RedirectFollower(new ProtocolDispatcher([handler]), runsOnWindows: runsOnWindows),
            handler,
            Context(Location() with { Body = body }),
            new RedirectPolicy());

        Diagnostics.Assert("handler.Contexts count", 1, handler.Contexts.Count());
        Assert.HasCount(1, handler.Contexts);
        return result;
    }

    private void AssertRewindFailure(TransferResult result, int status, CurlExitCode exitCode, string message)
    {
        Diagnostics.Assert("result.ExitCode", exitCode, result.ExitCode);
        Assert.AreEqual(exitCode, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", message, result.ErrorMessage);
        Assert.AreEqual(message, result.ErrorMessage);
        Diagnostics.Assert("result.Report!.ResponseCode", status, result.Report!.ResponseCode);
        Assert.AreEqual(status, result.Report!.ResponseCode);
        Diagnostics.Assert("result.Report.RedirectCount", 1, result.Report.RedirectCount);
        Assert.AreEqual(1, result.Report.RedirectCount);
        Diagnostics.Assert("result.Report.EffectiveUrl", Next, result.Report.EffectiveUrl);
        Assert.AreEqual(Next, result.Report.EffectiveUrl);
        Diagnostics.Assert("result.Report.RedirectUrl", null, result.Report.RedirectUrl);
        Assert.IsNull(result.Report.RedirectUrl);
    }

    private Task<TransferResult> FollowWith(HopProxySelector selector, IProtocolHandler handler, ITransferContext context) =>
        FollowLogged(new RedirectFollower(new ProtocolDispatcher([handler]), selector), handler, context, new RedirectPolicy());

    private static TransferResult Redirect(
        int status,
        string location,
        long headerSize = 0,
        long requestSize = 0,
        int connections = 0,
        long download = 0) =>
        TransferResult.Success(0) with
        {
            Report = new TransferReport
            {
                ResponseCode = status,
                RedirectUrl = location,
                HeaderSize = headerSize,
                RequestSize = requestSize,
                ConnectionCount = connections,
                DownloadSize = download,
            },
        };

    private static TransferResult Ok(int status, long bytes) =>
        TransferResult.Success(bytes) with { Report = new TransferReport { ResponseCode = status } };

    private static TransferResult Timed(TransferResult result, long started, long completed) =>
        result with
        {
            Report = result.Report! with { Timings = new TransferTimings(started, null, null, null, null, completed) },
        };

    /// <summary>
    /// Serves http, https, ftp, ftps, file, dict and scp, answering each call with the next
    /// scripted result and repeating the last one when the script runs out.
    /// </summary>
    private sealed class ScriptedHandler(params TransferResult[] script) : IProtocolHandler
    {
        public List<ITransferContext> Contexts { get; } = [];

        public List<(ITransferContext First, TransferResult Result)> ChainsFinished { get; } = [];

        public ValueTask TransferChainFinishedAsync(ITransferContext first, TransferResult result)
        {
            ChainsFinished.Add((first, result));
            return ValueTask.CompletedTask;
        }

        public IReadOnlyCollection<string> SupportedSchemes => ["http", "https", "ftp", "ftps", "file", "dict", "scp"];

        public List<byte[]> Uploads { get; } = [];

        public List<byte[]> StreamBodies { get; } = [];

        public bool ReadsUploads { get; init; } = true;

        public string DescribeScript() =>
            string.Join(
                ", ",
                script.Select(result => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{result.ExitCode} {result.Report?.ResponseCode} {result.Report?.RedirectUrl}").TrimEnd()));

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            Contexts.Add(context);
            if (ReadsUploads && context.Upload is { } upload)
            {
                using MemoryStream sent = new();
                upload.CopyTo(sent);
                Uploads.Add(sent.ToArray());
            }

            if (context.Http?.Body is StreamBody body)
            {
                using MemoryStream sent = new();
                body.Content.CopyTo(sent);
                StreamBodies.Add(sent.ToArray());
            }

            return ValueTask.FromResult(script[Math.Min(Contexts.Count, script.Length) - 1]);
        }
    }

    /// <summary>
    /// Serves http as a server that takes <c>firstDelay</c> to answer the first request with
    /// <c>firstResult</c> and never answers any later one, holding each later hop to
    /// <c>-m</c> counted from <see cref="ITransferContext.OperationStarted" /> as the HTTP
    /// handler does, and failing it with the HTTP handler's exit 28 message.
    /// </summary>
    private sealed class ClockedHandler(TimeSpan firstDelay, TransferResult firstResult) : IProtocolHandler
    {
        private int calls;

        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            TimeProvider time = context.TimeProvider;
            long started = context.OperationStarted ?? time.GetTimestamp();
            if (calls++ == 0)
            {
                await Task.Delay(firstDelay, time);
                return firstResult;
            }

            await Task.Delay(context.MaxTime!.Value - time.GetElapsedTime(started), time);
            long elapsed = (long)time.GetElapsedTime(started).TotalMilliseconds;
            return TransferResult.Failure(
                CurlExitCode.OperationTimedOut,
                string.Create(CultureInfo.InvariantCulture, $"Operation timed out after {elapsed} milliseconds with 0 bytes received"),
                0);
        }
    }

    /// <summary>
    /// A readable stream that cannot seek, as standard input is for <c>-T -</c>.
    /// </summary>
    private sealed class NonSeekableStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }

    /// <summary>A seekable stream whose position cannot be set, as a sized read-callback upload with no seek callback.</summary>
    private sealed class OneWayStream(byte[] content) : MemoryStream(content)
    {
        public const string Message = "necessary data rewind wasn't possible";

        public override long Position
        {
            get => base.Position;
            set => throw new IOException(Message);
        }
    }

    /// <summary>
    /// A readable stream that cannot seek but rewinds to its start through
    /// <see cref="IUploadRewinder" />, as libcurl's read callback does through its seek callback,
    /// counting each rewind and failing each with <c>failure</c> when one is given.
    /// </summary>
    private sealed class RewinderStream(byte[] content, string? failure = null) : MemoryStream(content), IUploadRewinder
    {
        public int Rewinds { get; private set; }

        public override bool CanSeek => false;

        public bool HasBeenRead => Position > 0;

        public string? RewindToStart()
        {
            Rewinds++;
            if (failure is null)
            {
                Position = 0;
            }

            return failure;
        }
    }

    /// <summary>
    /// An <see cref="ITransferProgress" /> that counts the reports it receives, standing in
    /// for <c>Curl.Console</c>'s progress meter so a test can tell its instance apart from
    /// <see cref="NoTransferProgress.Instance" />.
    /// </summary>
    private sealed class RecordingTransferProgress : ITransferProgress
    {
        public int ReportCount { get; private set; }

        public void ReportTransferStarted() => ReportCount++;

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => ReportCount++;

        public void ReportUploaded(long bytesSoFar, long? expectedTotal) => ReportCount++;
    }

    /// <summary>
    /// An <see cref="ITransferEvents" /> that ignores every event, standing in for
    /// <c>Curl.Console</c>'s verbose sink so a test can tell its instance apart from
    /// <see cref="NoTransferEvents.Instance" />.
    /// </summary>
    private sealed class IgnoringTransferEvents : ITransferEvents
    {
        public void ReportInfo(string text)
        {
        }

        public void ReportConnectionOpened(ConnectionOpenedEvent opened)
        {
        }

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataSent(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }

    /// <summary>
    /// A time source whose timestamps count milliseconds.
    /// </summary>
    private sealed class MillisecondTimeProvider : TimeProvider
    {
        public override long TimestampFrequency => 1000;
    }
}
