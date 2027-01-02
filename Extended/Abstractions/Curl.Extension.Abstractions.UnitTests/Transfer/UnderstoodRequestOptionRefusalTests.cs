using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions;

/// <summary>Which option is refused, by which name, and what counts as giving one (ADR-2006).</summary>
[TestClass]
public sealed class UnderstoodRequestOptionRefusalTests
{
    private static readonly CurlUrl Url = CurlUrl.Parse("amqp://host/q");

    private static TransferContext Plain(HttpRequestOptions? http = null) => new() { Url = Url, Output = Stream.Null, Http = http };

    [TestMethod]
    public void RefusalOf_NoOption_IsNull() => Assert.IsNull(UnderstoodRequestOptionRefusal.RefusalOf(Plain(new()), RequestOptions.None));

    [TestMethod]
    public void RefusalOf_EachOption_NamesItWithExit4()
    {
        (TransferContext Context, string Name)[] cases =
        [
            (Plain(new() { Body = new BytesBody("a"u8.ToArray(), "text/plain") }), "-F/--form"),
            (new() { Url = Url, Output = Stream.Null, PostData = "a"u8.ToArray() }, "-d/--data or --json"),
            (new() { Url = Url, Output = Stream.Null, Upload = Stream.Null }, "-T/--upload-file"),
            (new() { Url = Url, Output = Stream.Null, NoBody = true }, "-I/--head"),
            (Plain(new() { CustomMethod = "DELETE" }), "-X/--request"),
            (Plain(new() { Headers = ["X-A: b"] }), "-H/--header"),
            (new() { Url = Url, Output = Stream.Null, TimeCondition = new TimeCondition(DateTimeOffset.UnixEpoch, TimeConditionKind.IfModifiedSince) }, "-z/--time-cond"),
            (new() { Url = Url, Output = Stream.Null, Append = true, Upload = Stream.Null }, "-a/--append"),
            (new() { Url = Url, Output = Stream.Null, QuoteCommands = ["noop"] }, "-Q/--quote"),
            (Plain(new() { CookieStrings = "c=d" }), "-b/--cookie"),
            (new() { Url = Url, Output = Stream.Null, Credentials = new System.Net.NetworkCredential("u", "p") }, "-u/--user, nor credentials from a netrc file or the URL"),
            (Plain(new() { BearerToken = "t" }), "--oauth2-bearer"),
        ];

        foreach ((TransferContext context, string name) in cases)
        {
            RequestOptions understood = name == "-a/--append" ? RequestOptions.UploadFile : RequestOptions.None;

            Assert.AreEqual(
                TransferResult.Failure(CurlExitCode.NotBuiltIn, $"amqp:// does not support {name}"),
                UnderstoodRequestOptionRefusal.RefusalOf(context, understood));
        }
    }

    [TestMethod]
    public void RefusalOf_AppendWithNothingToUpload_IsNull() =>
        Assert.IsNull(UnderstoodRequestOptionRefusal.RefusalOf(new TransferContext { Url = Url, Output = Stream.Null, Append = true }, RequestOptions.None));

    [TestMethod]
    public void RefusalOf_HeadersOfAHookOrOfJson_IsNull()
    {
        HttpRequestOptions http = new() { Headers = ["Content-Type: application/json", "Accept: application/json", "DPoP: x"], ExtensionHeaderCount = 1 };

        Assert.IsNull(UnderstoodRequestOptionRefusal.RefusalOf(Plain(http), RequestOptions.None));
    }

    [TestMethod]
    public void RefusalOf_WithNoContext_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => UnderstoodRequestOptionRefusal.RefusalOf(null!, RequestOptions.None));
}
