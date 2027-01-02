using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.Syslog.Client;

/// <summary>
/// Pins that <c>syslog://</c> refuses <c>--oauth2-bearer</c> before anything is connected (BL-7722, ADR-2058);
/// <see cref="SyslogProtocolHandlerTests" /> pins its refusal of <c>-u</c>.
/// </summary>
[TestClass]
public sealed class SyslogBearerTokenRefusalTests
{
    [TestMethod]
    [DataRow("syslog")]
    [DataRow("syslogs")]
    public void RefusalOf_ABearerToken_IsExit4(string scheme)
    {
        var handler = (IDeclaresRequestOptions)SyslogExtension.CreateHandler(new ProtocolHandlerServices(null!, null!, null!, null!));
        TransferContext context = new() { Url = CurlUrl.Parse($"{scheme}://log.example/"), Output = Stream.Null, PostData = new byte[1], Http = new HttpRequestOptions { BearerToken = "secret" } };

        TransferResult? refusal = UnderstoodRequestOptionRefusal.RefusalOf(context, handler.UnderstoodRequestOptions);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.NotBuiltIn, $"{scheme}:// does not support --oauth2-bearer"), refusal);
    }
}
