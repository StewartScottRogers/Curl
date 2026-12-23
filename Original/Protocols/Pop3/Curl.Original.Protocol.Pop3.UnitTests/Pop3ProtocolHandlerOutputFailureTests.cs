using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins a body the output refuses, as when <c>-o</c> names a file that cannot be created (STD-547):
/// measured on curl 8.24.0 with <c>Record-CurlExchange.ps1 -Pop3</c> and <c>-sS -v -o no/dir/f</c>:
/// exit 23, <c>%{size_download}</c> 0, <c>{ [24 bytes data]</c>, <c>* closing connection #0</c> and
/// no <c>QUIT</c>.
/// </summary>
[TestClass]
public sealed class Pop3ProtocolHandlerOutputFailureTests
{
    private const string Opening =
        "+OK POP3 ready <1896.697170952@localhost>\r\n"
        + "+OK Capability list follows\r\nUSER\r\n.\r\n";

    private const string Message = "From: sender@example.com\r\n.\r\n";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("pop3://127.0.0.1:18111/1", "RETR 1\r\n", DisplayName = "RETR")]
    [DataRow("pop3://127.0.0.1:18111/", "LIST\r\n", DisplayName = "LIST")]
    public async Task ExecuteAsync_OutputRefusesTheBody_FailsWithExit23AndSendsNoQuit(string url, string command)
    {
        var connection = new ScriptedConnection([.. new[] { Opening, "+OK 26 octets\r\n" + Message, "+OK Bye\r\n" }.Select(Encoding.Latin1.GetBytes)]);
        var events = new RecordingTransferEvents();
        using var output = new FailingOutputStream(new IOException("Could not create the output file."));
        var context = new TransferContext { Url = CurlUrl.Parse(url), Output = output, Events = events };
        Diagnostics.ArrangeRun(url, connection.Script);

        TransferResult result = await new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider()).ExecuteAsync(context);

        Diagnostics.ActTransfer(result, events, connection.Sent);
        Diagnostics.AssertValues("exit code", CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("Failure writing output to destination, passed 24 returned 0", result.ErrorMessage);
        Assert.AreEqual(0, result.BytesTransferred);
        CollectionAssert.AreEqual((string[])["{ 24"], events.Transcript.Where(line => line.StartsWith('{')).ToArray());
        CollectionAssert.AreEqual(
            (string[])["* Failure writing output to destination, passed 24 returned 0", "* closing connection #0"],
            events.Transcript.TakeLast(2).ToArray());
        Assert.EndsWith(command, Encoding.Latin1.GetString(connection.Sent));
    }

    [TestMethod]
    public async Task ExecuteAsync_OutputTakesPartOfAPiece_NamesWhatItAccepted()
    {
        var connection = new ScriptedConnection([.. new[] { Opening, "+OK 26 octets\r\n" + Message }.Select(Encoding.Latin1.GetBytes)]);
        using var output = new FailingOutputStream(new OutputWriteFailedException(3, "The reader has gone."));
        var context = new TransferContext { Url = CurlUrl.Parse("pop3://127.0.0.1:18111/1"), Output = output };
        Diagnostics.ArrangeRun("pop3://127.0.0.1:18111/1", connection.Script);

        TransferResult result = await new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider()).ExecuteAsync(context);

        Diagnostics.AssertValues("error message", "Failure writing output to destination, passed 24 returned 3", result.ErrorMessage);
        Assert.AreEqual("Failure writing output to destination, passed 24 returned 3", result.ErrorMessage);
    }
}
