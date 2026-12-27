using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// A transfer whose read TLS refused ends with curl's exit code and text in every protocol, however its handler words the failure
/// (BL-7432, ADR-1993; measured with curl 8.24.0's Schannel build).
/// </summary>
[TestClass]
public sealed class EndPointReportingProtocolHandlerTlsRefusalTests
{
    private const string InvalidToken =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid";

    [TestMethod]
    [DataRow("imaps")]
    [DataRow("pop3s")]
    [DataRow("smtps")]
    [DataRow("ftps")]
    [DataRow("gophers")]
    [DataRow("wss")]
    [DataRow("mqtts")]
    public async Task ExecuteAsync_TlsRefusedAMessage_EndsWithExit35AndItsText(string scheme)
    {
        TransferResult result = await ExecuteAsync(scheme, refuses: true, CurlExitCode.RecvError);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(InvalidToken, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ASendMetTheRefusedMessage_EndsWithExit55AndItsText()
    {
        TransferResult result = await ExecuteAsync("pop3s", refuses: true, CurlExitCode.SendError);

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(InvalidToken, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("ftps", false, DisplayName = "TLS refused nothing")]
    [DataRow("https", true, DisplayName = "HTTP words its own failure")]
    public async Task ExecuteAsync_OtherwiseFailedReceive_IsTheHandlersOwn(string scheme, bool refuses)
    {
        TransferResult result = await ExecuteAsync(scheme, refuses, CurlExitCode.RecvError);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("response reading failed", result.ErrorMessage);
    }

    private static async Task<TransferResult> ExecuteAsync(string scheme, bool refuses, CurlExitCode exitCode)
    {
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler(scheme, async _ =>
            {
                await Task.Yield();
                if (refuses)
                {
                    TransferTlsRefusal.Note(new MissingCloseNotifyException(InvalidToken) { ExitCode = CurlExitCode.SslConnectError });
                }

                return TransferResult.Failure(exitCode, "response reading failed");
            }),
            new ConnectionEndPointRecorder());
        return await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse($"{scheme}://127.0.0.1/"), Output = new MemoryStream() });
    }
}
