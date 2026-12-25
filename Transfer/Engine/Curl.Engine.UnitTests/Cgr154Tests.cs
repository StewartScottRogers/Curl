using Curl.Api.Options.Tls;
using Curl.Networking;
using HttpVersion = Curl.Api.Options.Http.HttpVersion;

namespace Curl.Engine;

/// <summary>
/// CGR-154: curl 8.22.0's Schannel build ignores <c>--doh-cert-status</c>, as it ignores <c>--cert-status</c>
/// (ADR-0795): a DoH server stapling no OCSP response still answers, and the name resolves (measured). Under
/// <c>--http3</c> the Windows curl to match is the LibreSSL build, which checks it (curl 8.24.0, ADR-1840). The OpenSSL
/// build asks for and checks the stapled status on the DoH handshake.
/// </summary>
[TestClass]
public sealed class Cgr154Tests
{
    [TestMethod]
    [DataRow(HttpVersion.None, true, false)]
    [DataRow(HttpVersion.Http2, true, false)]
    [DataRow(HttpVersion.Http3, true, true)]
    [DataRow(HttpVersion.Http3Only, true, true)]
    [DataRow(HttpVersion.None, false, true)]
    [DataRow(HttpVersion.Http3, false, true)]
    public void DohOf_DohVerifyStatus_ChecksTheStatusOnSchannelBuildOnlyUnderHttp3(HttpVersion httpVersion, bool matchesSchannelBuild, bool expected)
    {
        TlsClientOptions doh = TlsClientOptionsMapping.DohOf(new EasyTlsOptions { DohVerifyStatus = true }, httpVersion, matchesSchannelBuild);

        Assert.AreEqual(expected, doh.RequireCertificateStatus);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void DohOf_VerifyStatusOfTheTransferUnderHttp3_DoesNotReachTheDohServer(bool matchesSchannelBuild)
    {
        TlsClientOptions doh = TlsClientOptionsMapping.DohOf(new EasyTlsOptions { VerifyStatus = true }, HttpVersion.Http3, matchesSchannelBuild);

        Assert.AreEqual(TlsClientOptionsMapping.DohOf(new EasyTlsOptions(), HttpVersion.None, matchesSchannelBuild), doh);
    }
}
