using System.Globalization;
using System.Text;
using Curl.Kerberos;

namespace Curl.Authentication;

/// <summary>
/// Pins how an S3 request path is canonicalized for Signature Version 4, as curl 8.24.0 signs it
/// (BL-7151, STD-594): every byte but an unreserved one or <c>/</c> is percent-encoded, and a
/// <c>%XX</c> escape already in the path is not encoded again. The signatures are those curl
/// 8.24.0 sent for the same request.
/// </summary>
[TestClass]
public sealed class AwsSigV4S3CanonicalPathTests
{
    [TestMethod]
    [DataRow("/b/dt=2026-01-01/f.csv", "/b/dt%3D2026-01-01/f.csv", DisplayName = "equals")]
    [DataRow("/b/report(1).pdf", "/b/report%281%29.pdf", DisplayName = "parentheses")]
    [DataRow("/b/a+b:c'd@e,f;g&h$i!j*k", "/b/a%2Bb%3Ac%27d%40e%2Cf%3Bg%26h%24i%21j%2Ak", DisplayName = "sub-delimiters")]
    [DataRow("/b/x%20y%2Fz%3D", "/b/x%20y%2Fz%3D", DisplayName = "existing escapes")]
    [DataRow("/b/%zz%", "/b/%25zz%25", DisplayName = "percent that starts no escape")]
    [DataRow("/b/~-._x", "/b/~-._x", DisplayName = "unreserved")]
    public void CanonicalPath_S3_EncodesAllButUnreservedSlashAndEscapes(string path, string expected)
    {
        string canonical = AwsSigV4UriEncoding.CanonicalPath(path, "s3", Encoding.UTF8);

        Assert.AreEqual(expected, canonical);
    }

    [TestMethod]
    [DataRow("/b/a=b(c)+d:e'f@g,h;i&j$k!l", "9e7573487bd7bff808f6ad4d0a3cfc1c574a555f1642fa590cf0141e2fc1c7c1")]
    [DataRow("/b/x%20y%2Fz%3D%zz%", "c0405c74c2f389d1b79b60dfd062efa87f33da121df8b024f159babca084cf6c")]
    public void Sign_S3Path_SignsWhatCurl8240Signed(string path, string expectedSignature)
    {
        AwsSigV4Request request = new()
        {
            SigV4Parameter = "aws:amz:us-east-1:s3",
            UserName = "AKID",
            Password = "SECRET",
            Method = "GET",
            HostName = "127.0.0.1",
            HostHeaderValue = "127.0.0.1",
            Path = path,
            Query = null,
            CustomHeaders = ["X-Amz-Date: 20250101T000000Z"],
            IsGetOrHead = true,
        };
        DateTimeOffset now = DateTimeOffset.Parse("2025-01-01T00:00:00Z", CultureInfo.InvariantCulture);

        AwsSigV4SigningResult result = new AwsSigV4Signer(new FixedTimeProvider(now), Encoding.Latin1).Sign(request);

        StringAssert.EndsWith(result.HeaderLines[0], "Signature=" + expectedSignature);
    }
}
