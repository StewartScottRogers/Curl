using System.Net;

namespace Curl.Extension.CodeGeneration.UnitTests;

/// <summary>
/// EXT-338: no request setting is lost silently. Every property of a transfer and of its HTTP options is either set here
/// and changes the generated C# and PowerShell (written, or named as left out), or is listed as no request setting. A new
/// property fails <see cref="EveryProperty_IsEitherTriedOrListedAsNoRequestSetting" /> until it is put in one of the two.
/// </summary>
[TestClass]
public sealed class EveryRequestSettingTests
{
    private static readonly Dictionary<string, HttpRequestOptions> HttpSettings = new()
    {
        ["CustomMethod"] = new() { CustomMethod = "PATCH" },
        ["Headers"] = new() { Headers = ["X-A: 1"] },
        ["UserAgent"] = new() { UserAgent = "agent" },
        ["Referer"] = new() { Referer = "http://r/" },
        ["CookieStrings"] = new() { CookieStrings = "a=b" },
        ["HasCookieFiles"] = new() { HasCookieFiles = true },
        ["Body"] = new() { Body = new BytesBody("a=1"u8.ToArray(), "text/x") },
        ["FollowRedirects"] = new() { FollowRedirects = true },
        ["MaxRedirects"] = new() { FollowRedirects = true, MaxRedirects = 3 },
        ["Compressed"] = new() { Compressed = true },
        ["AuthSchemes"] = new() { AuthSchemes = HttpAuthSchemes.Digest },
        ["BearerToken"] = new() { BearerToken = "t", AuthSchemes = HttpAuthSchemes.Bearer },
        ["AwsSigV4"] = new() { AwsSigV4 = "aws:amz" },
        ["AutoReferer"] = new() { AutoReferer = true },
        ["SendsCredentialsToOtherOrigins"] = new() { SendsCredentialsToOtherOrigins = true },
        ["AllowedRedirectSchemes"] = new() { AllowedRedirectSchemes = new HashSet<string> { "https" } },
        ["Fail"] = new() { Fail = HttpFailMode.Fail },
        ["Version"] = new() { Version = HttpVersionPreference.Http2 },
        ["HappyEyeballsTimeout"] = new() { HappyEyeballsTimeout = TimeSpan.FromSeconds(3) },
        ["ContinueWait"] = new() { ContinueWait = TimeSpan.FromSeconds(3) },
        ["TransferEncoding"] = new() { TransferEncoding = true },
        ["PassesContentCoding"] = new() { PassesContentCoding = true },
        ["PassesTransferCoding"] = new() { PassesTransferCoding = true },
        ["IgnoreContentLength"] = new() { IgnoreContentLength = true },
        ["AllowHttp09Reply"] = new() { AllowHttp09Reply = true },
        ["Http200Aliases"] = new() { Http200Aliases = ["OK"] },
        ["RequestTarget"] = new() { RequestTarget = "*" },
        ["ForwardProxy"] = new() { ForwardProxy = new ProxyEndpoint(ProxyKind.Http, "p", 1, null) },
        ["OverUnixSocket"] = new() { OverUnixSocket = true },
        ["SendBytesPerSecond"] = new() { SendBytesPerSecond = 1 },
        ["ReceiveBytesPerSecond"] = new() { ReceiveBytesPerSecond = 1 },
    };

    private static readonly Dictionary<string, Func<TransferContext>> TransferSettings = new()
    {
        ["Url"] = () => new() { Url = CurlUrl.Parse("http://other/"), Output = Stream.Null },
        ["Upload"] = () => new() { Url = Url, Output = Stream.Null, Upload = new MemoryStream("u"u8.ToArray()) },
        ["ResumeFrom"] = () => new() { Url = Url, Output = Stream.Null, ResumeFrom = 5 },
        ["ResumeUploadFromUnknownOffset"] = () => new() { Url = Url, Output = Stream.Null, Upload = new MemoryStream(), ResumeUploadFromUnknownOffset = true },
        ["RangeText"] = () => new() { Url = Url, Output = Stream.Null, RangeText = "5-9" },
        ["MaxFileSize"] = () => new() { Url = Url, Output = Stream.Null, MaxFileSize = 1 },
        ["NoBody"] = () => new() { Url = Url, Output = Stream.Null, NoBody = true },
        ["TimeCondition"] = () => new() { Url = Url, Output = Stream.Null, TimeCondition = new TimeCondition(DateTimeOffset.UnixEpoch, TimeConditionKind.IfModifiedSince) },
        ["PostData"] = () => new() { Url = Url, Output = Stream.Null, PostData = "a"u8.ToArray() },
        ["PostWithoutData"] = () => new() { Url = Url, Output = Stream.Null, PostWithoutData = true },
        ["Credentials"] = () => new() { Url = Url, Output = Stream.Null, Credentials = new NetworkCredential("u", "p") },
        ["ConvertLineEndings"] = () => new() { Url = Url, Output = Stream.Null, ConvertLineEndings = true },
        ["ConnectTimeout"] = () => new() { Url = Url, Output = Stream.Null, ConnectTimeout = TimeSpan.FromSeconds(1) },
        ["MaxTime"] = () => new() { Url = Url, Output = Stream.Null, MaxTime = TimeSpan.FromSeconds(1) },
        ["Proxy"] = () => new() { Url = Url, Output = Stream.Null, Proxy = new ProxyEndpoint(ProxyKind.Http, "p", 1, null) },
    };

    // Set by curl itself while it runs, about the output, about another protocol, or said by another setting here.
    private static readonly string[] NoRequestSettings =
    [
        "ExtensionHeaderCount", "AuthProbeHeaders", "ProxyHeaders", "CommandLineTextEncoding", "MaySendStoredCookies",
        "FollowedToAnotherOrigin", "AuthorizationHeaderWithheld", "SendsCookieStrings", "RedirectsFollowed",
        "ResponseHeadersStored", "AuthSchemePicked", "KeptDigestAuthorization", "KeptProxyDigestAuthorization",
<<<<<<< HEAD
        "ProxyAuthSchemePicked", "HoldsDigestNonce", "HoldsProxyDigestNonce",
        "KeptDigestChallenges", "KeptProxyChallenges", "DigestStaysAvailable", "EarlierResponseWasHttp10", "KeepSendingOnError",
=======
        "ProxyAuthSchemePicked", "HoldsDigestNonce", "HoldsProxyDigestNonce", "ProxyDigestStaysAvailable",
        "KeptDigestChallenges", "DigestStaysAvailable", "EarlierResponseWasHttp10", "KeepSendingOnError",
>>>>>>> 33b854ae48 (fix(http): BL-7609 count a refused proxy Digest answer as each platform's curl does)
        "ResendsOnDeadReusedConnection", "AcceptEncoding", "SaslAuthorizationIdentity", "ServiceName", "HttpSignature",
        "ProxyTransferType", "ProxyTunnel", "ProxyHttp2", "AltSvcRoute", "TcpFirstAttemptVersion", "AltSvcStore", "HstsStore",
        "ContentCodedBodyTap", "TriesTcpBeforeQuic",
    ];

    private static CurlUrl Url => CurlUrl.Parse("http://h/");

    [TestMethod]
    public void EveryProperty_IsEitherTriedOrListedAsNoRequestSetting()
    {
        var tried = HttpSettings.Keys.Concat(TransferSettings.Keys).Concat(NoRequestSettings).ToHashSet();

        var unlisted = typeof(HttpRequestOptions).GetProperties().Select(property => property.Name)
            .Where(name => !tried.Contains(name))
            .ToArray();

        Assert.IsEmpty(unlisted, "HTTP options the code generator may lose silently: " + string.Join(", ", unlisted));
    }

    [TestMethod]
    public void EveryTransferProperty_IsTriedOrBelongsToTheOutputOrAnotherProtocol()
    {
        string[] elsewhere =
        [
            "Output", "HeaderOutput", "DumpHeaderOutput", "RemoteTime", "Range", "UploadSizeIsDeclared", "UserNameGivenEmpty",
            "ReceiveBufferSize", "TelnetOptions", "TftpBlockSize", "TftpNoOptions", "FtpDisableEpsv", "FtpSkipPasvIp",
            "FtpFileMethod", "FtpCreateDirectories", "FtpAccount", "FtpAlternativeToUser", "FtpSendPret", "ListOnly", "UseAscii",
            "Append", "FtpPort", "FtpUseEprt", "FtpAcceptTimeout", "FtpServerResponseTimeout", "SslLevel", "FtpSslControlOnly",
            "FtpCommandChannelClearing", "QuoteCommands", "CreateFileMode", "PathAsIs", "OperationStarted", "NoProxy", "Http",
            "Mail", "Ssh", "TimeProvider", "Events", "Progress", "DiagnosticLog", "CancellationToken",
        ];

        var unlisted = typeof(ITransferContext).GetProperties().Select(property => property.Name)
            .Where(name => !TransferSettings.ContainsKey(name) && !elsewhere.Contains(name))
            .ToArray();

        Assert.IsEmpty(unlisted, "Transfer settings the code generator may lose silently: " + string.Join(", ", unlisted));
    }

    [TestMethod]
    public void EachHttpSetting_ChangesTheGeneratedCode()
    {
        var plain = new TransferContext { Url = Url, Output = Stream.Null, Http = new() };

        var lost = HttpSettings
            // Invoke-RestMethod decompresses by itself, so --compressed shows in the C# only.
            .Where(setting => setting.Key == "Compressed"
                ? CSharpProgram.For([GeneratedRequest.From(plain)]) == CSharpProgram.For([GeneratedRequest.From(new TransferContext { Url = Url, Output = Stream.Null, Http = setting.Value })])
                : IsLost(plain, new TransferContext { Url = Url, Output = Stream.Null, Http = setting.Value }))
            .Select(setting => setting.Key)
            .ToArray();

        Assert.IsEmpty(lost, "Lost silently: " + string.Join(", ", lost));
    }

    [TestMethod]
    public void EachTransferSetting_ChangesTheGeneratedCode()
    {
        var plain = new TransferContext { Url = Url, Output = Stream.Null };

        var lost = TransferSettings.Where(setting => IsLost(plain, setting.Value())).Select(setting => setting.Key).ToArray();

        Assert.IsEmpty(lost, "Lost silently: " + string.Join(", ", lost));
    }

    [TestMethod]
    public void From_ARangeOrAResumedDownload_WritesTheRangeCurlSends()
    {
        var range = GeneratedRequest.From(new TransferContext { Url = Url, Output = Stream.Null, RangeText = "5-9" });
        var resumed = GeneratedRequest.From(new TransferContext { Url = Url, Output = Stream.Null, ResumeFrom = 5 });
        var given = GeneratedRequest.From(new TransferContext { Url = Url, Output = Stream.Null, RangeText = "5-9", Http = new() { Headers = ["Range: bytes=1-2"] } });

        Assert.AreEqual(new KeyValuePair<string, string>("Range", "bytes=5-9"), range.Headers.Single());
        Assert.AreEqual(new KeyValuePair<string, string>("Range", "bytes=5-"), resumed.Headers.Single());
        Assert.AreEqual(new KeyValuePair<string, string>("Range", "bytes=1-2"), given.Headers.Single());
        StringAssert.Contains(CSharpProgram.For([range]), "request.Headers.TryAddWithoutValidation(\"Range\", \"bytes=5-9\");");
        StringAssert.Contains(PowerShellScript.For([range]), "'Range' = 'bytes=5-9'");
    }

    [TestMethod]
    public void From_ARangeWithABody_WritesContentRangeButNotForAForm()
    {
        var posted = GeneratedRequest.From(new TransferContext { Url = Url, Output = Stream.Null, RangeText = "5-9", PostData = "abc"u8.ToArray() });
        var form = GeneratedRequest.From(new TransferContext { Url = Url, Output = Stream.Null, RangeText = "5-9", Http = new() { Body = new StreamBody(new MemoryStream("f"u8.ToArray()), 1, "multipart/form-data") } });

        Assert.AreEqual("bytes 5-9/3", posted.ContentHeaders.Single(header => header.Key == "Content-Range").Value);
        Assert.IsFalse(posted.Headers.Any(header => header.Key == "Range"));
        Assert.IsFalse(form.Headers.Any(header => header.Key is "Range" or "Content-Range"));
    }

    [TestMethod]
    public void From_AResumedPost_SendsNothing()
    {
        var request = GeneratedRequest.From(new TransferContext { Url = Url, Output = Stream.Null, ResumeFrom = 1, PostData = "abc"u8.ToArray() });

        Assert.AreEqual(GeneratedRequest.ResumedBodyRefusal, request.Refusal);
    }

    private static bool IsLost(TransferContext plain, TransferContext set) =>
        CSharpProgram.For([GeneratedRequest.From(plain)]) == CSharpProgram.For([GeneratedRequest.From(set)])
        || PowerShellScript.For([GeneratedRequest.From(plain)]) == PowerShellScript.For([GeneratedRequest.From(set)]);
}
