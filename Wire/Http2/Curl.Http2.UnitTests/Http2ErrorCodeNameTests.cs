namespace Curl.Http2;

/// <summary>Pins <see cref="Http2ErrorCodeName" /> to nghttp2's names for the codes of RFC 9113 section 7.</summary>
[TestClass]
public sealed class Http2ErrorCodeNameTests
{
    [TestMethod]
    [DataRow(Http2ErrorCode.NoError, "NO_ERROR")]
    [DataRow(Http2ErrorCode.RefusedStream, "REFUSED_STREAM")]
    [DataRow(Http2ErrorCode.Cancel, "CANCEL")]
    [DataRow(Http2ErrorCode.Http11Required, "HTTP_1_1_REQUIRED")]
    [DataRow((Http2ErrorCode)0xe, "unknown")]
    [DataRow((Http2ErrorCode)uint.MaxValue, "unknown")]
    public void Of_GivesNghttp2sName(Http2ErrorCode errorCode, string expected) =>
        Assert.AreEqual(expected, Http2ErrorCodeName.Of(errorCode));
}
