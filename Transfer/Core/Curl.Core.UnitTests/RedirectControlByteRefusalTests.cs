using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins BL-7318: what <c>-L</c> says of a redirect target whose authority holds a control byte or DEL, as curl 8.24.0
/// does (measured on Windows with <c>Record-CurlExchange.ps1</c> on 2026-12-24).
/// </summary>
[TestClass]
public sealed class RedirectControlByteRefusalTests
{
    private const string PortReason = "Port number was not a decimal number between 0 and 65535";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("http://127.0.0.1\t:8/a", "Bad hostname")]
    [DataRow("http://127.0.0.1\u007f:8/a", "Bad hostname")]
    [DataRow("//127.0.0.1\t:8/a", "Bad hostname")]
    [DataRow("http://u\tv@127.0.0.1:8/a", "Bad user")]
    [DataRow("http://u\u0001v:p@127.0.0.1:8/a", "Bad user")]
    [DataRow("http://u\tv:p\tw@ho\tst:99999/a", "Bad user")]
    [DataRow("http://a\tb@c@127.0.0.1:8/a", "Bad user")]
    [DataRow("//u\tv@127.0.0.1:8/a", "Bad user")]
    [DataRow("http://u:p\tw@ho\tst:8/a", "Bad password")]
    [DataRow("//u:p\tw@127.0.0.1:8/a", "Bad password")]
    [DataRow("http://127.0.0.1:8\t/a", PortReason)]
    [DataRow("http://ho\tst:99999/a", PortReason)]
    [DataRow("http://[::1]:80\t/a", PortReason)]
    [DataRow("http://[::1\t]:80/a", "Bad IPv6 address")]
    [DataRow("file://ho\tst/a", "Bad file:// URL")]
    public async Task FollowAsync_ControlByteInTheAuthority_FailsWithCurlsReason(string location, string reason)
    {
        OneAnswerHandler handler = new(TransferResult.Success(0) with
        {
            Report = new TransferReport { ResponseCode = 302, RedirectUrl = location },
        });
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:20731/start"),
            Output = Stream.Null,
            Http = new HttpRequestOptions { FollowRedirects = true },
            TimeProvider = TimeProvider.System,
        };
        Diagnostics.Arrange("Location", location);

        TransferResult result = await new RedirectFollower(new ProtocolDispatcher([handler])).FollowAsync(context, new RedirectPolicy());

        Diagnostics.Assert("result.ExitCode", CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Diagnostics.Assert("result.ErrorMessage", $"The redirect target URL could not be parsed: {reason}", result.ErrorMessage);
        Assert.AreEqual($"The redirect target URL could not be parsed: {reason}", result.ErrorMessage);
        Assert.AreEqual(1, handler.Calls);
    }

    private sealed class OneAnswerHandler(TransferResult answer) : IProtocolHandler
    {
        public int Calls { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            Calls++;
            return ValueTask.FromResult(answer);
        }
    }
}
