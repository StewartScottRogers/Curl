using System.Diagnostics.CodeAnalysis;

namespace Curl.Extension.Abstractions.Connection;

/// <summary>ADR-2004 (BL-7470): a lookup about a transfer's server goes through the proxy variable of that transfer's scheme too.</summary>
[TestClass]
public sealed class EndpointProxySelectionTests
{
    private static readonly Uri Resolver = new("https://192.0.2.53:53/");

    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "proxy.example", 3128, null);

    private readonly List<string> asked = [];

    private string? proxiedScheme;

    private string? failingScheme;

    [TestMethod]
    [DataRow("https", "https://192.0.2.53:53/", DisplayName = "the endpoint's own scheme first")]
    [DataRow("ftps", "https://192.0.2.53:53/ ftps://192.0.2.53:53/", DisplayName = "then a transfer's scheme")]
    [DataRow("imap", "https://192.0.2.53:53/ ftps://192.0.2.53:53/ imap://192.0.2.53:53/", DisplayName = "then the next one's")]
    [DataRow(null, "https://192.0.2.53:53/ ftps://192.0.2.53:53/ imap://192.0.2.53:53/", DisplayName = "none for any")]
    public void AlsoBySchemesOf_AProxyForOneScheme_ChoosesItAndAsksNoFurther(string? scheme, string expected)
    {
        proxiedScheme = scheme;

        bool selected = EndpointProxySelection.AlsoBySchemesOf(Select, ["http://a.test/", "FTPS://b.test/", "https://c.test/", "ftps://d.test/", "imap://e.test/", "file:///f", "{x,y}://g.test/"])(Resolver, out ProxyEndpoint? proxy, out TransferResult? failure);

        Assert.IsTrue(selected);
        Assert.IsNull(failure);
        Assert.AreEqual(scheme is null ? null : Proxy, proxy);
        Assert.AreEqual(expected, string.Join(' ', asked.Distinct()));
    }

    [TestMethod]
    [DataRow("https", 1)]
    [DataRow("ftps", 2)]
    public void AlsoBySchemesOf_AProxyThatCannotBeUsed_FailsAndAsksNoFurther(string scheme, int askedCount)
    {
        failingScheme = scheme;

        bool selected = EndpointProxySelection.AlsoBySchemesOf(Select, ["ftps://b.test/", "imap://e.test/"])(Resolver, out ProxyEndpoint? proxy, out TransferResult? failure);

        Assert.IsFalse(selected);
        Assert.IsNull(proxy);
        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, failure!.ExitCode);
        Assert.HasCount(askedCount, asked);
    }

    private bool Select(Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure)
    {
        asked.Add(endpoint.AbsoluteUri);
        proxy = endpoint.Scheme == proxiedScheme ? Proxy : null;
        failure = endpoint.Scheme == failingScheme ? TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "unusable") : null;
        return failure is null;
    }
}
