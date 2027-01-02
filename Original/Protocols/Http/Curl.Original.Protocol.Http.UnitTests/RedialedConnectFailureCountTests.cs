using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7706 (Surly fitness finding STD-653): a connect that fails after a proxy closed on its
/// <c>407</c> and was dialled again reports both connections in <c>%{num_connects}</c>.
/// </summary>
[TestClass]
public sealed class RedialedConnectFailureCountTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(0, 1)]
    [DataRow(1, 2)]
    public async Task ExecuteAsync_ConnectFailsAfterRedials_CountsEveryConnection(int redials, int expectedConnects)
    {
        ConnectResult failed = ConnectResult.Failed(CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 407", new ConnectTimings(0, 0, 0, null))
            .WithReconnectCount(redials);
        Diagnostics.Arrange("redials before the refusal", redials);

        TransferResult result = await new HttpProtocolHandler(new QueueConnector(failed), new SilentAuthenticator()).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("https://127.0.0.1:1/"),
            Output = new MemoryStream(),
        });

        Diagnostics.Act("exit code", result.ExitCode);
        Diagnostics.Assert("connections", expectedConnects, result.Report?.ConnectionCount);
        Assert.AreEqual(expectedConnects, result.Report?.ConnectionCount);
    }
}
