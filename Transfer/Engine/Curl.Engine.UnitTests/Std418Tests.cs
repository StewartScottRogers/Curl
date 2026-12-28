using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// STD-418: <c>--disallow-username-in-url</c> refuses the URL before the handle takes a scheme, so <c>%{scheme}</c>
/// prints nothing, unlike a login denied or a credentials-in-redirect refusal that has a report.
/// </summary>
[TestClass]
public sealed class Std418Tests
{
    [TestMethod]
    public void RequestSchemeOf_UsernameInUrlRefusedBeforeConnecting_IsNull()
    {
        TransferResult result = TransferResult.Failure(CurlExitCode.LoginDenied, RedirectFollower.CredentialsInUrlMessage);

        Assert.IsNull(TransferInfoFromReport.RequestSchemeOf("pop3://u:p@127.0.0.1:1/", result));
    }

    [TestMethod]
    public void RequestSchemeOf_LoginDeniedByTheServer_IsTheUrlsScheme()
    {
        TransferResult result = TransferResult.Failure(CurlExitCode.LoginDenied, "Access denied");

        Assert.AreEqual("pop3", TransferInfoFromReport.RequestSchemeOf("pop3://u:p@127.0.0.1:1/", result));
    }

    [TestMethod]
    public void RequestSchemeOf_UsernameInRedirectRefusedAfterAReport_IsTheUrlsScheme()
    {
        TransferResult result = TransferResult.Failure(CurlExitCode.LoginDenied, RedirectFollower.CredentialsInUrlMessage)
            with
        { Report = new TransferReport() };

        Assert.AreEqual("http", TransferInfoFromReport.RequestSchemeOf("http://127.0.0.1:1/", result));
    }
}
