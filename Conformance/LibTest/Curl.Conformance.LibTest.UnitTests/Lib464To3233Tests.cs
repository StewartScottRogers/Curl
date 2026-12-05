using System.Net.Sockets;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.Options;
using Curl.Api.Options.Protocols;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib464To3233Tests
{
    [TestMethod]
    public async Task Lib2805_DownloadsEveryMatchWritingEachMatchLineToStdout()
    {
        EasyOptions? seen = null;
        var run = new PortRun(new FakeCurlEngine { Performing = o => { seen = o; o.Callbacks.FileNameMatch!("*.txt", "some%2etxt"); return CurlCode.Ok; } }, 2805, "ftp://x/percent/*.txt");

        LibTestResult result = await new Lib2805().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("lib2805", new Lib2805().ProgramName);
        Assert.AreEqual("match: 'some%2etxt' against pattern '*.txt'\n", run.OutputText);
        Assert.AreEqual("ftp://x/percent/*.txt", seen!.Network.Url);
        Assert.IsTrue(seen.Behaviour.WildcardMatch);
    }

    [TestMethod]
    public void Lib2805_Match_MatchesWhateverItIsAsked()
    {
        using var output = new MemoryStream();

        FileNameMatchResult answer = Lib2805.Match(output, "*", "a");

        Assert.AreEqual(FileNameMatchResult.Match, answer);
        Assert.AreEqual("match: 'a' against pattern '*'\n", System.Text.Encoding.UTF8.GetString(output.ToArray()));
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib2805.Match(null!, "*", "a"));
    }

    [TestMethod]
    public async Task Lib2805_FailingPerform_WritesItsCodeToStderrAndIsTheResult()
    {
        var run = new PortRun(new FakeCurlEngine { PerformResult = CurlCode.LoginDenied }, 2805, "ftp://x/*.txt");

        LibTestResult result = await new Lib2805().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)CurlCode.LoginDenied, result.ExitCode);
        Assert.AreEqual("curl_easy_perform() failed 67\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Lib2805_OnACleanedUpLibraryOrWithoutContextOrSteps_StopsOrThrows()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 2805, "ftp://x/");

        await Lib2805.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.MajorBad, run.Steps.Result);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib2805.TestAsync(null!, run.Steps, library, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib2805.TestAsync(run.Context, null!, library, CancellationToken.None));
    }

    [TestMethod]
    public async Task Lib3233_OptionsRequestFollowsRedirectsToRtspWithTheResolveEntry()
    {
        EasyOptions? seen = null;
        var run = new PortRun(new FakeCurlEngine { Performing = o => { seen = o; return CurlCode.Ok; } }, 3233, "rtsp://127.0.0.1:8996/32330001", "example.com:8996:127.0.0.1");

        LibTestResult result = await new Lib3233().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("lib3233", new Lib3233().ProgramName);
        Assert.AreEqual("rtsp://127.0.0.1:8996/32330001", seen!.Network.Url);
        Assert.AreEqual("rtsp://127.0.0.1:8996/32330001", seen.Protocols.Rtsp.StreamUri);
        Assert.AreEqual(RtspRequest.Options, seen.Protocols.Rtsp.Request);
        Assert.AreEqual("rtsp", seen.Network.RedirectProtocols);
        Assert.IsTrue(seen.Behaviour.Verbose);
        CollectionAssert.AreEqual(new[] { "example.com:8996:127.0.0.1" }, seen.Network.Resolve.ToArray());
    }

    [TestMethod]
    public async Task Lib3233_FailingPerform_IsTheResult()
    {
        var run = new PortRun(new FakeCurlEngine { PerformResult = CurlCode.RtspCseqError }, 3233, "rtsp://x/3233", "a:1:b");

        LibTestResult result = await new Lib3233().RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)CurlCode.RtspCseqError, result.ExitCode);
    }

    [TestMethod]
    public async Task Lib3233_WithoutAResolveArgument_AddsAnEmptyEntry()
    {
        EasyOptions? seen = null;
        var run = new PortRun(new FakeCurlEngine { Performing = o => { seen = o; return CurlCode.Ok; } }, 3233, "rtsp://x/3233");

        _ = await new Lib3233().RunAsync(run.Context, CancellationToken.None);

        Assert.HasCount(1, seen!.Network.Resolve);
    }

    [TestMethod]
    public async Task Lib3233_OnACleanedUpLibraryOrWithoutContextOrSteps_StopsOrThrows()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 3233, "rtsp://x/");

        await Lib3233.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.MajorBad, run.Steps.Result);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib3233.TestAsync(null!, run.Steps, library, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib3233.TestAsync(run.Context, null!, library, CancellationToken.None));
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new Lib3233().RunAsync(null!, CancellationToken.None));
    }

    [TestMethod]
    public async Task Lib464_VetoesTheHttpsRecordAnnounceAndAcceptsTheCouldntConnectThatFollows()
    {
        var socket = new FakeDnsServerSocket();
        int[] answers = [];
        var run = new PortRun(new FakeCurlEngine { Performing = o => { answers = [o.Callbacks.ResolverStart!(0), o.Callbacks.ResolverStart!(7)]; return CurlCode.CouldntConnect; } }, 464, "https://localhost:1/464");

        LibTestResult result = await new Lib464(() => socket).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("lib464", new Lib464(() => socket).ProgramName);
        CollectionAssert.AreEqual(new[] { 0, 1 }, answers);
        Assert.AreEqual(200000, socket.WaitedMicroseconds);
        Assert.IsTrue(socket.Disposed);
        Assert.AreEqual(string.Empty, run.Error.ToString());
    }

    [TestMethod]
    public async Task Lib464_SetsTheVerboseUnverifiedTransferOfTheCasesUrl()
    {
        EasyOptions? seen = null;
        var run = new PortRun(new FakeCurlEngine { Performing = o => { seen = o; return CurlCode.Ok; } }, 464, "https://localhost:1/464");

        _ = await new Lib464(() => new FakeDnsServerSocket()).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual("https://localhost:1/464", seen!.Network.Url);
        Assert.IsTrue(seen.Behaviour.Verbose);
        Assert.IsNotNull(seen.Callbacks.ResolverStart);
    }

    [TestMethod]
    [DataRow(CurlCode.Ok, (int)CurlCode.Obsolete44)]
    [DataRow(CurlCode.OperationTimedOut, (int)CurlCode.OperationTimedOut)]
    public async Task Lib464_AnyOtherPerformAnswer_IsReportedAndEndsTheProgram(CurlCode performed, int exitCode)
    {
        var run = new PortRun(new FakeCurlEngine { PerformResult = performed }, 464, "https://localhost:1/464");

        LibTestResult result = await new Lib464(() => new FakeDnsServerSocket()).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual($"curl_easy_perform should have returned CURLE_COULDNT_CONNECT but instead returned error {(int)performed}\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Lib464_WithoutAnAnnounceThatCarriesAResolverState_SaysTheTestNeedsAsynRr()
    {
        var run = new PortRun(new FakeCurlEngine { Performing = o => { o.Callbacks.ResolverStart!(0); o.Callbacks.ResolverStart!(0); return CurlCode.CouldntConnect; } }, 464, "https://localhost:1/464");

        LibTestResult result = await new Lib464(() => new FakeDnsServerSocket()).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("the HTTPS RR resolver-start announce never happened, this test needs asyn-rr support\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Lib464_WithAnotherNumberOfAnnounces_SaysHowManyThereWere()
    {
        var run = new PortRun(new FakeCurlEngine { Performing = o => { o.Callbacks.ResolverStart!(0); o.Callbacks.ResolverStart!(1); o.Callbacks.ResolverStart!(1); return CurlCode.CouldntConnect; } }, 464, "https://localhost:1/464");

        LibTestResult result = await new Lib464(() => new FakeDnsServerSocket()).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("Unexpected number of callbacks: 3\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Lib464_WhenAQueryReachedTheDnsServerSocket_FailsTheTest()
    {
        var run = new PortRun(new FakeCurlEngine { Performing = o => { o.Callbacks.ResolverStart!(0); o.Callbacks.ResolverStart!(1); return CurlCode.CouldntConnect; } }, 464, "https://localhost:1/464");

        LibTestResult result = await new Lib464(() => new FakeDnsServerSocket { DatagramArrives = true }).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("the HTTPS RR query was sent on the wire before the resolver-start callback could veto it\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Lib464_WhenTheSocketCannotBeCreated_EndsMajorBadBeforeAnythingIsInitialized()
    {
        int performs = 0;
        var run = new PortRun(new FakeCurlEngine { Performing = _ => { performs++; return CurlCode.Ok; } }, 464, "https://localhost:1/464");

        LibTestResult result = await new Lib464(() => throw new SocketException()).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, result.ExitCode);
        Assert.AreEqual("socket creation error\n", run.Error.ToString());
        Assert.AreEqual(0, performs);
    }

    [TestMethod]
    [DataRow(true, false, "bind() failed\n")]
    [DataRow(false, true, "getsockname() failed\n")]
    public async Task Lib464_WhenTheSocketCannotBeBoundOrNamed_ClosesItAndEndsMajorBad(bool bindFails, bool portFails, string line)
    {
        var socket = new FakeDnsServerSocket { BindFails = bindFails, PortFails = portFails };
        var run = new PortRun(new FakeCurlEngine(), 464, "https://localhost:1/464");

        LibTestResult result = await new Lib464(() => socket).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, result.ExitCode);
        Assert.AreEqual(line, run.Error.ToString());
        Assert.IsTrue(socket.Disposed);
    }

    [TestMethod]
    public async Task Lib464_OnACleanedUpLibraryOrWithNullArguments_StopsOrThrows()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 464, "https://localhost:1/464");
        var socket = new FakeDnsServerSocket();

        await Lib464.TestAsync(run.Context, run.Steps, library, socket, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.MajorBad, run.Steps.Result);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib464.TestAsync(null!, run.Steps, library, socket, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib464.TestAsync(run.Context, null!, library, socket, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await Lib464.TestAsync(run.Context, run.Steps, library, null!, CancellationToken.None));
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new Lib464(null!));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await new Lib464(() => socket).RunAsync(null!, CancellationToken.None));
    }

    [TestMethod]
    public async Task Lib464_FromThePortedTable_OpensARealLoopbackSocketAndSeesNoQueryOnIt()
    {
        var run = new PortRun(new FakeCurlEngine { PerformResult = CurlCode.CouldntConnect }, 464, "https://localhost:1/464");

        LibTestResult result = await LibTestPrograms.Ported.Find("lib464")!.RunAsync(run.Context, CancellationToken.None);

        // No announce reaches the fake engine's callback, so the program stops there, before it waits on the socket.
        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("the HTTPS RR resolver-start announce never happened, this test needs asyn-rr support\n", run.Error.ToString());
    }

    [TestMethod]
    public void Lib464DnsServerSocket_BindsToALoopbackPortAndSeesNoDatagram()
    {
        using var socket = new Lib464DnsServerSocket();

        socket.BindToLoopback();

        Assert.IsGreaterThan(0, socket.LocalPort);
        Assert.IsFalse(socket.DatagramArrivesWithin(0));
    }

    private sealed class FakeDnsServerSocket : ILib464DnsServerSocket
    {
        public bool BindFails { get; init; }

        public bool PortFails { get; init; }

        public bool DatagramArrives { get; init; }

        public bool Disposed { get; private set; }

        public int WaitedMicroseconds { get; private set; }

        public int LocalPort => PortFails ? throw new SocketException() : 40000;

        public void BindToLoopback()
        {
            if (BindFails)
            {
                throw new SocketException();
            }
        }

        public bool DatagramArrivesWithin(int microseconds)
        {
            WaitedMicroseconds = microseconds;
            return DatagramArrives;
        }

        public void Dispose() => Disposed = true;
    }
}
