using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins what <c>--retry</c> does to an <c>-o</c> file holding bytes its handler declared unrepeatable
/// (<see cref="UnrepeatableOutput" />, ADR-1692, EXT-235): they stay and the next attempt writes after them. A handler
/// that declares nothing has the file emptied, as curl does. <c>--remove-on-error</c> deletes the file with them once the transfer finally fails.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerRetryUnrepeatableOutputTests
{
    private readonly InMemoryFileSystem outputFiles = new();

    private string OutputText => Encoding.ASCII.GetString(outputFiles.Written["out.txt"].ToArray());

    [TestMethod]
    public async Task RunAsync_RetryAfterDeclaredMessagesAndAnEmptyAttempt_KeepsTheMessages()
    {
        int exitCode = await RunAsync(new MessageHandler(declaringAttempts: 2, ["msg1 msg2 msg3 "], []), retries: "1");

        Assert.AreEqual((int)CurlExitCode.OperationTimedOut, exitCode);
        Assert.AreEqual("msg1 msg2 msg3 ", OutputText);
    }

    [TestMethod]
    public async Task RunAsync_RetryThatReceivesMore_AppendsToTheDeclaredMessages()
    {
        await RunAsync(new MessageHandler(declaringAttempts: 2, ["one "], ["two "]), retries: "1");

        Assert.AreEqual("one two ", OutputText);
    }

    [TestMethod]
    public async Task RunAsync_RetryOfAHandlerThatDeclaresNothing_EmptiesTheFileAsCurlDoes()
    {
        await RunAsync(new MessageHandler(declaringAttempts: 0, ["one "], ["two "]), retries: "1");

        Assert.AreEqual("two ", OutputText);
    }

    [TestMethod]
    public async Task RunAsync_AttemptThatDeclaresNothingAfterADeclaredOne_IsCutBackToTheDeclaredBytes()
    {
        await RunAsync(new MessageHandler(declaringAttempts: 1, ["one "], ["again "], ["two "]), retries: "2");

        Assert.AreEqual("one two ", OutputText);
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("1")]
    public async Task RunAsync_RemoveOnErrorAndTheLastAttemptFails_DeletesTheDeclaredMessagesWithTheFile(string retries)
    {
        // The user asked for the removal, so it also takes what --retry kept (BL-7091, ADR-2028).
        int exitCode = await RunAsync(new MessageHandler(declaringAttempts: 2, ["msg1 "], ["msg2 "]), retries, "--remove-on-error");

        Assert.AreEqual((int)CurlExitCode.OperationTimedOut, exitCode);
        CollectionAssert.AreEqual(new[] { "out.txt" }, outputFiles.DeleteAttempts);
        Assert.IsFalse(outputFiles.Written.ContainsKey("out.txt"));
    }

    private Task<int> RunAsync(IProtocolHandler handler, string retries, params string[] more) =>
        new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([handler])),
                outputFiles,
                outputFiles,
                new MemoryStream(),
                new MemoryStream(),
                new MemoryStream(),
                runsOnWindows: false,
                timeProvider: new ImmediateTimerTimeProvider(),
                outputPaths: outputFiles)
            .RunAsync([.. more, "-sS", "--retry", retries, "-o", "out.txt", "stomp://broker/q"]);

    /// <summary>
    /// Writes each attempt's messages to the output, then times out, as a subscription ended by <c>-m</c> does. The
    /// first <paramref name="declaringAttempts" /> attempts declare their messages unrepeatable.
    /// </summary>
    private sealed class MessageHandler(int declaringAttempts, params string[][] attempts) : IProtocolHandler
    {
        private int attempt;

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["stomp"];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            bool declares = attempt < declaringAttempts;
            long written = 0;
            foreach (string message in attempts[attempt++])
            {
                await context.Output.WriteAsync(Encoding.ASCII.GetBytes(message), context.CancellationToken);
                if (declares)
                {
                    await UnrepeatableOutput.FlushDeclaringUnrepeatableAsync(context.Output, context.CancellationToken);
                }

                written += message.Length;
            }

            return TransferResult.Failure(CurlExitCode.OperationTimedOut, "Operation timed out", written);
        }
    }
}
