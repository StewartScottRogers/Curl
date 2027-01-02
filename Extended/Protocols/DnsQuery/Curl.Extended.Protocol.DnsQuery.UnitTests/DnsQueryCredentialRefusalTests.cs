using System.Net;
using Curl.Extended.Protocol.DnsQuery.Client;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.DnsQuery.UnitTests;

/// <summary>Pins that <c>dns://</c> refuses credentials, which DNS has no field for, before anything is connected (BL-7722, ADR-2058).</summary>
[TestClass]
public sealed class DnsQueryCredentialRefusalTests
{
    [TestMethod]
    public void RefusalOf_AUserAndPassword_IsExit4() =>
        AssertRefused(new TransferContext { Url = Url, Output = Stream.Null, Credentials = new NetworkCredential("user", "secret") }, "-u/--user");

    [TestMethod]
    public void RefusalOf_ABearerToken_IsExit4() =>
        AssertRefused(new TransferContext { Url = Url, Output = Stream.Null, Http = new HttpRequestOptions { BearerToken = "secret" } }, "--oauth2-bearer");

    private static CurlUrl Url { get; } = CurlUrl.Parse("dns://dns.example/example.com");

    // The services are null, so a handler that connected would fail.
    private static void AssertRefused(TransferContext context, string option)
    {
        var handler = (IDeclaresRequestOptions)DnsQueryExtension.CreateHandler(new ProtocolHandlerServices(null!, null!, null!, null!));

        TransferResult refusal = UnderstoodRequestOptionRefusal.RefusalOf(context, handler.UnderstoodRequestOptions)!;

        Assert.AreEqual(CurlExitCode.NotBuiltIn, refusal.ExitCode);
        StringAssert.StartsWith(refusal.ErrorMessage, $"dns:// does not support {option}");
        Assert.DoesNotContain("secret", refusal.ErrorMessage!);
    }
}
