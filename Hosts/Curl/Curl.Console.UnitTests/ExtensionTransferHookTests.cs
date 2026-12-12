using System.Text;
using Curl.Cli;
using Curl.Engine;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that the Console passes the transfer hooks an option group's extension options activate down to the
/// engine (ADR-1007): a transfer with the option given runs the hook, and one without it gets no hook.
/// </summary>
[TestClass]
public sealed class ExtensionTransferHookTests
{
    private const string Response = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";
    private static readonly ExtensionOption HookOption = new("test-hook", ExtensionOptionArgument.Value, "Test hook");

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly MemoryStream standardInput = new();
    private readonly ScriptedConnector server = new([Encoding.Latin1.GetBytes(Response)]);
    private readonly HeaderAddingHook hook = new();

    private string RequestText => Encoding.Latin1.GetString(server.Written);

    [TestMethod]
    public async Task RunAsync_ExtensionOptionGiven_RunsItsTransferHook()
    {
        int exitCode = await RunAsync("-sS", "--test-hook", "on", "http://127.0.0.1:20601/");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.Contains("X-Test-Hook: on\r\n", RequestText);
        Assert.AreEqual(1, hook.FinishedTransfers);
        Assert.AreEqual("ok", Encoding.UTF8.GetString(standardOutput.ToArray()));
    }

    [TestMethod]
    public async Task RunAsync_ExtensionOptionGiven_LendsTheHookCurlsConnectorAndALoopbackListener()
    {
        int exitCode = await RunAsync("-sS", "--test-hook", "on", "http://127.0.0.1:20601/");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.AreSame(server, hook.Services?.Connector);
        Assert.IsInstanceOfType<TcpConnectionListener>(hook.Services?.Listener);
        Assert.Contains("X-Test-Hook: on\r\nX-Test-Token: fetched\r\n", RequestText);
    }

    // BL-6735 (ADR-1633): the run's standard input is the one the hook is lent, so --ws-repl reads what -d @- reads.
    [TestMethod]
    public async Task RunAsync_ExtensionOptionGiven_LendsTheHookTheRunsStandardInput()
    {
        int exitCode = await RunAsync("-sS", "--test-hook", "on", "http://127.0.0.1:20601/");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.AreSame(standardInput, hook.Services?.StandardInput);
    }

    // BL-6737 (ADR-1635): what the hook writes to its services' standard error reaches the run's standard error, as the sign-in line of --oauth2-device does.
    [TestMethod]
    public async Task RunAsync_ExtensionOptionGiven_LendsTheHookTheRunsStandardErrorToWriteTo()
    {
        int exitCode = await RunAsync("-sS", "--test-hook", "on", "http://127.0.0.1:20601/");
        await hook.Services!.StandardError.WriteLineAsync("To sign in, open https://example.com/device and enter the code ABCD");

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("To sign in, open https://example.com/device and enter the code ABCD" + Environment.NewLine, Encoding.UTF8.GetString(standardError.ToArray()));
    }
    [TestMethod]
    public async Task RunAsync_ExtensionOptionNotGiven_RunsNoTransferHook()
    {
        int exitCode = await RunAsync("-sS", "http://127.0.0.1:20601/");

        Assert.AreEqual(0, exitCode, Encoding.UTF8.GetString(standardError.ToArray()));
        Assert.DoesNotContain("X-Test-Hook", RequestText);
        Assert.AreEqual(0, hook.FinishedTransfers);
        Assert.IsNull(hook.Services);
    }

    [TestMethod]
    public void ExtensionTransferHooksOf_NoExtensionOptionGiven_PassesNoHookToTheEngine()
    {
        Assert.IsNull(CurlComposition.ExtensionTransferHooksOf(new CommandLineOptions(), [ActivatedByTheTestOption], server, new TcpConnectionListener()));
        Assert.IsNull(CurlComposition.ExtensionTransferHooksOf(new CommandLineOptions(), server, new TcpConnectionListener()));
    }

    [TestMethod]
    public async Task RunAsync_ATransferHookRefusesItsOptions_PrintsACommandLineErrorWithoutDotNetText()
    {
        int exitCode = await CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                new MemoryStream(),
                server,
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                extensionOptions: [HookOption],
                extensionTransferHookActivators: [_ => throw new ArgumentException("--test-hook needs --other", "values")])
            .RunAsync(["--test-hook", "x", "http://127.0.0.1/"]);

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual(
            "curl: --test-hook needs --other" + Environment.NewLine + CommandLineRefusal.TryHelpLine + Environment.NewLine,
            Encoding.UTF8.GetString(standardError.ToArray()).Replace("\r\n", "\n").Replace("\n", Environment.NewLine));
    }

    private ITransferHook? ActivatedByTheTestOption(ExtensionOptionValues values) =>
        values.ValueOf(HookOption) is { } value ? hook.WithValue(value) : null;

    private Task<int> RunAsync(params string[] arguments) =>
        CurlComposition.CreateRunner(
                standardOutput,
                standardError,
                standardInput,
                server,
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                extensionOptions: [HookOption],
                extensionTransferHookActivators: [ActivatedByTheTestOption])
            .RunAsync(arguments);

    private sealed class HeaderAddingHook : ITransferHook
    {
        private string value = string.Empty;

        public int FinishedTransfers { get; private set; }

        public HeaderAddingHook WithValue(string given)
        {
            value = given;
            return this;
        }

        public IEnumerable<string> RequestHeadersFor(ITransferContext context) => [$"X-Test-Hook: {value}"];

        public void TransferFinished(TransferResult result) => FinishedTransfers++;

        public TransferHookServices? Services { get; private set; }

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, TransferHookServices services, Func<ITransferContext, ValueTask<TransferResult>> next)
        {
            Services = services;
            return next(context.WithRequestHeaders(["X-Test-Token: fetched"]));
        }
    }
}
