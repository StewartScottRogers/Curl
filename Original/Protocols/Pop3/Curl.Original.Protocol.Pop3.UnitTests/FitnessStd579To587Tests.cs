using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// STD-579, STD-584 and STD-587 (BL-7056), each measured with curl 8.24.0 and <c>Record-CurlExchange.ps1 -Script</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd579To587Tests
{
    private const string LoggedIn = "+OK ready\r\n+OK\r\nUSER\r\n.\r\n";

    private static async Task<(TransferResult Result, string Sent)> RunAsync(TransferContext context, string replies, bool hangs = true, Action? whenItHangs = null)
    {
        var connection = new ScriptedConnection(replies.Length == 0 ? [] : [Encoding.Latin1.GetBytes(replies)]) { HangsWhenExhausted = hangs, WhenItHangs = whenItHangs };
        var handler = new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());
        TransferResult result = await handler.ExecuteAsync(context);
        return (result, Encoding.Latin1.GetString(connection.Sent));
    }

    private static TransferContext For(TimeProvider? clock = null, TimeSpan? connectTimeout = null, TimeSpan? serverTimeout = null) => new()
    {
        Url = CurlUrl.Parse("pop3://u:p@127.0.0.1:18579/1"),
        Output = Stream.Null,
        TimeProvider = clock ?? TimeProvider.System,
        ConnectTimeout = connectTimeout,
        FtpServerResponseTimeout = serverTimeout ?? TimeSpan.FromSeconds(60),
    };

    [TestMethod]
    public async Task ExecuteAsync_ConnectTimeoutBeforeTheGreeting_SaysServerResponseTimeout()
    {
        HandAdvancedClock clock = new();

        var (result, sent) = await RunAsync(
            For(clock, connectTimeout: TimeSpan.FromMilliseconds(50)), string.Empty, whenItHangs: () => clock.Advance(TimeSpan.FromMilliseconds(50)));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("server response timeout", result.ErrorMessage);
        Assert.DoesNotContain("QUIT", sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_RetrNeverAnswered_SaysQuit()
    {
        var (result, sent) = await RunAsync(For(new ServerResponseExpiredClock()), LoggedIn);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.IsTrue(sent.EndsWith("RETR 1\r\nQUIT\r\n", StringComparison.Ordinal), sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_RetrReplyTooLarge_SaysQuit()
    {
        var (result, sent) = await RunAsync(For(), LoggedIn + "+OK " + new string('x', 70000) + "\r\n", hangs: false);

        Assert.AreEqual(CurlExitCode.TooLarge, result.ExitCode, result.ErrorMessage);
        Assert.IsTrue(sent.EndsWith("RETR 1\r\nQUIT\r\n", StringComparison.Ordinal), sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_GreetingTooLarge_SaysNothing()
    {
        var (result, sent) = await RunAsync(For(), "+OK " + new string('x', 70000) + "\r\n", hangs: false);

        Assert.AreEqual(CurlExitCode.TooLarge, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(string.Empty, sent);
    }

    [TestMethod]
    public void ResponseReadingFailedWithErrno_OnLinux_IsElevenAsCurl8240()
    {
        Assert.AreEqual("response reading failed (errno: 11)", Pop3SessionMessages.ResponseReadingFailedWithErrno(isWindows: false, isMacOs: false));
    }

    [TestMethod]
    public async Task ExecuteAsync_QuitReplyOutlastsTheServerResponseTimeout_StillSucceeds()
    {
        ScriptedConnection connection = new([Encoding.Latin1.GetBytes(LoggedIn + "+OK\r\nbody\r\n.\r\n")]) { HangsWhenExhausted = true };
        ExpiresAfterQuitClock clock = new(() => Encoding.Latin1.GetString(connection.Sent).EndsWith("QUIT\r\n", StringComparison.Ordinal));
        var handler = new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());

        TransferResult result = await handler.ExecuteAsync(For(clock, serverTimeout: TimeSpan.FromMilliseconds(50)));
        string sent = Encoding.Latin1.GetString(connection.Sent);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsTrue(sent.EndsWith("QUIT\r\n", StringComparison.Ordinal), sent);
    }
}
