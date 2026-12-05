using Curl.Api.Codes;
using Curl.Api.Info;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib3234Tests
{
    /// <summary>An engine whose handles report, one read after another, the <paramref name="reads"/> as their info, and whose raw send answers <paramref name="sendAnswer"/>.</summary>
    private static FakeCurlEngine EngineReading(TransferInfo[] reads, CurlCode sendAnswer = CurlCode.UnsupportedProtocol, Func<EasyOptionsCall, CurlCode>? performing = null)
    {
        int read = 0;
        var connection = new FakeConnectOnlyConnection();
        connection.Sends.Enqueue((sendAnswer, 0));
        int performs = 0;
        return new FakeCurlEngine
        {
            Informing = () => reads[Math.Min(read++, reads.Length - 1)],
            ConnectOnly = connection,
            Performing = _ => performing?.Invoke(new EasyOptionsCall(++performs)) ?? CurlCode.Ok,
        };
    }

    private sealed record EasyOptionsCall(int Number);

    private static TransferInfo[] Happy => [Socket(5), Socket(6), new TransferInfo { ConnectionId = -1 }, new TransferInfo()];

    private static TransferInfo Socket(long socket) => new() { ActiveSocket = socket };

    private static async Task<(LibTestResult Result, PortRun Run)> RunAsync(FakeCurlEngine engine)
    {
        var run = new PortRun(engine, 3234, "http://x/3234");
        return (await new Lib3234().RunAsync(run.Context, CancellationToken.None), run);
    }

    [TestMethod]
    public async Task ProgramName_IsLib3234_AndNullArgumentsThrow()
    {
        await using CurlLibrary library = CurlGlobal.Init(new FakeCurlEngine());
        var run = new PortRun(new FakeCurlEngine(), 3234, "http://x/");

        Assert.AreEqual("lib3234", new Lib3234().ProgramName);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib3234.TestAsync(null!, run.Steps, library, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib3234.TestAsync(run.Context, null!, library, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib3234.TestAsync(run.Context, run.Steps, null!, CancellationToken.None).AsTask());
    }

    [TestMethod]
    public async Task Run_TheConnectionIsForgottenOnAPoolChange_EndsOkAndCleansEverythingUp()
    {
        FakeCurlEngine engine = EngineReading(Happy);

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual(2, engine.CreatedEasies.Count);
        Assert.AreEqual(2, engine.DisposedEasyCount);
        CollectionAssert.AreEqual(new[] { Curl.Api.EngineContracts.Share.CurlLockData.Connect }, engine.LastShare!.Shared.ToArray());
    }

    [TestMethod]
    public async Task Run_OnACleanedUpLibrary_EndsFailure()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 3234, "http://x/");

        await Lib3234.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.Failure, run.Steps.Result);
    }

    [TestMethod]
    public async Task Run_WhenTheShareRefusesTheConnectionPool_EndsFailureAndCleansTheShareUpNot()
    {
        var engine = new FakeCurlEngine { ShareResult = CurlShareCode.BadOption };

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual(0, engine.CreatedEasies.Count);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public async Task Run_WhenAnEasyInitFails_EndsEasyInit(int failingInit)
    {
        var holder = new PortRun.LibraryHolder();
        FakeCurlEngine engine = failingInit == 1
            ? new FakeCurlEngine { CreatingShare = () => PortRun.CleanUpWhen(holder, true) }
            : PortRun.CleaningUpOnEasy(holder, 1);
        var run = new PortRun(engine, 3234, "http://x/");
        holder.Library = CurlGlobal.Init(engine);

        await Lib3234.TestAsync(run.Context, run.Steps, holder.Library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
        Assert.AreEqual(failingInit - 1, engine.CreatedEasies.Count);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public async Task Run_WhenAConnectOnlyPerformFails_EndsWithItsCode(int failingPerform)
    {
        FakeCurlEngine engine = EngineReading(Happy, performing: call => call.Number == failingPerform ? CurlCode.CouldntConnect : CurlCode.Ok);

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)CurlCode.CouldntConnect, result.ExitCode);
    }

    [TestMethod]
    [DataRow(-1L, 6L)]
    [DataRow(5L, -1L)]
    [DataRow(5L, 5L)]
    public async Task Run_WhenTheTwoSocketsAreNotDistinct_SaysSoAndEndsFailure(long first, long second)
    {
        var (result, run) = await RunAsync(EngineReading([Socket(first), Socket(second)]));

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("failed to create two distinct connections\n", run.Error.ToString());
    }

    [TestMethod]
    [DataRow(7L, -1L)]
    [DataRow(-1L, 8L)]
    public async Task Run_WhenTheConnectionSurvivesThePoolChange_SaysSoAndEndsFailure(long connectionId, long socketAfter)
    {
        TransferInfo[] reads = [Socket(5), Socket(6), new TransferInfo { ConnectionId = connectionId }, Socket(socketAfter)];

        var (result, run) = await RunAsync(EngineReading(reads));

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("connection survived a connection pool change\n", run.Error.ToString());
    }

    [TestMethod]
    [DataRow(CurlCode.Ok)]
    [DataRow(CurlCode.Again)]
    public async Task Run_WhenTheRawSendUsesAConnection_SaysSoAndEndsFailure(CurlCode sendAnswer)
    {
        var (result, run) = await RunAsync(EngineReading(Happy, sendAnswer));

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("raw send used a connection from the new pool\n", run.Error.ToString());
    }
}
