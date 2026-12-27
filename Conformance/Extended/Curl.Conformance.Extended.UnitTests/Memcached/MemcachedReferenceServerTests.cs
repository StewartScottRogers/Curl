using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.Memcached;
using Curl.Conformance.Extended.UnitTests.Harness;
using Curl.Console;

namespace Curl.Conformance.Extended.UnitTests.Memcached;

/// <summary>
/// The reference memcached server against the bytes memcached 1.6.39 was measured to answer (BL-7452 Notes), driven by fixed
/// client bytes, and by an <c>--http0.9</c> run of curl over TCP and over TLS.
/// </summary>
[TestClass]
public sealed class MemcachedReferenceServerTests
{
    private const string Account = "alice s3cret";

    private const string Unauthenticated = "CLIENT_ERROR unauthenticated\r\n";

    private const string Login = "set auth 0 0 12\r\nalice s3cret\r\n";

    [TestMethod]
    public async Task ServeAsync_CasesM1ToM17_AnswersAsMemcachedDoes()
    {
        (string Request, string Reply)[] cases =
        [
            ("set greeting 0 0 5\r\nhello\r\n", "STORED\r\n"),
            ("get greeting\r\n", "VALUE greeting 0 5\r\nhello\r\nEND\r\n"),
            ("get missing\r\n", "END\r\n"),
            ("add greeting 0 0 5\r\nagain\r\n", "NOT_STORED\r\n"),
            ("set caf\u00c3\u00a9 7 60 0\r\n\r\n", "STORED\r\n"),
            ("get caf\u00c3\u00a9\r\n", "VALUE caf\u00c3\u00a9 7 0\r\n\r\nEND\r\n"),
            ("append greeting 0 0 4\r\n\nEND\r\n", "STORED\r\n"),
            ("get greeting\r\n", "VALUE greeting 0 9\r\nhello\nEND\r\nEND\r\n"),
            ("set visits 0 0 1\r\n9\r\n", "STORED\r\n"),
            ("incr visits 1\r\n", "10\r\n"),
            ("decr visits 50\r\n", "0\r\n"),
            ("get visits\r\n", "VALUE visits 0 2\r\n0 \r\nEND\r\n"),
            ("incr greeting 1\r\n", "CLIENT_ERROR cannot increment or decrement non-numeric value\r\n"),
            ("touch greeting -1\r\n", "TOUCHED\r\n"),
            ("get greeting\r\n", "END\r\n"),
            ("delete visits\r\n", "DELETED\r\n"),
            ("delete visits\r\n", "NOT_FOUND\r\n"),
            ("flush_all\r\n", "OK\r\n"),
            ("get caf\u00c3\u00a9\r\n", "END\r\n"),
        ];

        await AssertRepliesAsync(new MemcachedReferenceServer(), cases);
    }

    [TestMethod]
    public async Task ServeAsync_TheOtherCommandsCurlSends_AnswersAsMemcachedDoes()
    {
        (string Request, string Reply)[] cases =
        [
            ("replace a 0 0 1\r\nx\r\n", "NOT_STORED\r\n"),
            ("append a 0 0 1\r\nx\r\n", "NOT_STORED\r\n"),
            ("prepend a 0 0 1\r\nx\r\n", "NOT_STORED\r\n"),
            ("incr a 1\r\n", "NOT_FOUND\r\n"),
            ("touch a 60\r\n", "NOT_FOUND\r\n"),
            ("gat 60 a\r\n", "END\r\n"),
            ("gat 60\r\n", "END\r\n"),
            ("add a 4294967297 0 1\r\nb\r\n", "STORED\r\n"),
            ("get a\r\n", "VALUE a 1 1\r\nb\r\nEND\r\n"),
            ("replace a 3 0 1\r\nc\r\n", "STORED\r\n"),
            ("append a 9 100 1\r\nd\r\n", "STORED\r\n"),
            ("prepend a 0 0 1 noreply\r\ne\r\n", "STORED\r\n"),
            ("gat 60 a\r\n", "VALUE a 3 3\r\necd\r\nEND\r\n"),
            ("gat x a\r\n", "CLIENT_ERROR invalid exptime argument\r\n"),
            ("touch a x\r\n", "CLIENT_ERROR invalid exptime argument\r\n"),
            ("set n 0 0 20\r\n18446744073709551615\r\n", "STORED\r\n"),
            ("incr n 1\r\n", "0\r\n"),
            ("incr n x\r\n", "CLIENT_ERROR invalid numeric delta argument\r\n"),
            ("delete n 0\r\n", "DELETED\r\n"),
            ("fetch a\r\n", "ERROR\r\n"),
            ("GET a\r\n", "ERROR\r\n"),
            ("\r\n", "ERROR\r\n"),
            ("get\r\n", "ERROR\r\n"),
            ("get a b c\r\n", "ERROR\r\n"),
            ("incr a\r\n", "ERROR\r\n"),
            ("set k 0 0\r\n", "ERROR\r\n"),
            ("set k 0 0 -1\r\n", "CLIENT_ERROR bad command line format\r\n"),
            ($"get {new string('k', 251)}\r\n", "CLIENT_ERROR bad command line format\r\n"),
            ($"set {new string('k', 251)} 0 0 5\r\nhello\r\n", "CLIENT_ERROR bad command line format\r\nERROR\r\n"),
            ("set b 0 0 5\r\nhelloXX\r\n", "CLIENT_ERROR bad data chunk\r\nERROR\r\n"),
            ("version x\n", "VERSION 1.6.39\r\n"),
        ];

        await AssertRepliesAsync(new MemcachedReferenceServer(), cases);
    }

    [TestMethod]
    public async Task ServeAsync_ValuesOverOneMebibyte_AreRefusedAndOnlySetDropsTheOlderValue()
    {
        const string TooLarge = "SERVER_ERROR object too large for cache\r\n";
        const string Kept = "VALUE k 0 1\r\na\r\nEND\r\n";
        string over = $"0 0 1048577\r\n{new string('z', 1048577)}\r\n";

        await AssertRepliesAsync(new MemcachedReferenceServer(), [
            ("set k 0 0 1\r\na\r\n", "STORED\r\n"),
            ("replace k " + over, TooLarge),
            ("get k\r\n", Kept),
            ($"append k 0 0 1048576\r\n{new string('z', 1048576)}\r\n", TooLarge),
            ("get k\r\n", Kept),
            ("set k " + over, TooLarge),
            ("get k\r\n", "END\r\n"),
        ]);
    }

    [TestMethod]
    public async Task ServeAsync_ExpiryTimes_AreSecondsFromNowUpToThirtyDaysAndUnixTimesAbove()
    {
        SteppedClock clock = new();
        const string Found = "VALUE k 0 1\r\na\r\nEND\r\n";
        MemcachedReferenceServer server = new(time: clock);

        await AssertRepliesAsync(server, [
            ("set k 0 60 1\r\na\r\n", "STORED\r\n"),
            ("set old 0 2592001 1\r\na\r\n", "STORED\r\n"),
            ("get old\r\n", "END\r\n"),
            ("set gone 0 -1 1\r\na\r\n", "STORED\r\n"),
            ("add gone 0 9999999999999 1\r\nb\r\n", "STORED\r\n"),
            ("get k\r\n", Found),
            ("stats\r\n", $"STAT pid 1\r\nSTAT time {clock.Now.ToUnixTimeSeconds()}\r\nSTAT version 1.6.39\r\nSTAT curr_items 2\r\nEND\r\n"),
        ]);
        clock.Now += TimeSpan.FromSeconds(61);
        await AssertRepliesAsync(server, [("get k\r\n", "END\r\n")]);
    }

    [TestMethod]
    [DataRow("2147483647", true)]
    [DataRow("2147483648", false)]
    [DataRow("4294967295", false)]
    [DataRow("4294967296", true)]
    [DataRow("-2147483648", false)]
    [DataRow("-2147483649", true)]
    [DataRow("9223372036854775807", false)]
    public async Task ServeAsync_AnExptimeWiderThan32Bits_KeepsItsLowBitsSigned(string exptime, bool isKept)
    {
        string after = isKept ? "VALUE k 0 1\r\nx\r\nEND\r\n" : "END\r\n";

        await AssertRepliesAsync(new MemcachedReferenceServer(time: new SteppedClock()), [
            ($"set k 0 {exptime} 1\r\nx\r\n", "STORED\r\n"),
            ("get k\r\n", after),
            ("set k 0 0 1\r\nx\r\n", "STORED\r\n"),
            ($"touch k {exptime}\r\n", "TOUCHED\r\n"),
            ("get k\r\n", after),
            ("set k 0 0 1\r\nx\r\n", "STORED\r\n"),
            ($"gat {exptime} k\r\n", "VALUE k 0 1\r\nx\r\nEND\r\n"),
            ("get k\r\n", after),
        ]);
    }

    [TestMethod]
    public async Task ServeAsync_AnExptimePast64Bits_IsRefused() =>
        await AssertRepliesAsync(new MemcachedReferenceServer(), [
            ("set k 0 9223372036854775808 1\r\nx\r\n", "CLIENT_ERROR bad command line format\r\nERROR\r\n"),
            ("touch k 9223372036854775808\r\n", "CLIENT_ERROR invalid exptime argument\r\n"),
            ("gat 9223372036854775808 k\r\n", "CLIENT_ERROR invalid exptime argument\r\n"),
        ]);

    [TestMethod]
    public async Task ServeAsync_CasesL1AndL4_LogInAndKeepThePasswordOutOfTheItems()
    {
        await AssertRepliesAsync(new MemcachedReferenceServer(Account), [
            ("version\r\n", Unauthenticated),
            (Login, "STORED\r\n"),
            ("get auth\r\n", "END\r\n"),
            ("version\r\n", "VERSION 1.6.39\r\n"),
            (Login, "STORED\r\n"),
            ("get auth\r\n", "VALUE auth 0 12\r\nalice s3cret\r\nEND\r\n"),
        ]);
        await AssertRepliesAsync(new MemcachedReferenceServer(), [("version\r\n", "VERSION 1.6.39\r\n"), (Login, "STORED\r\n")]);
    }

    [TestMethod]
    public async Task ServeAsync_CasesL2AndL3BeforeTheLogin_RefusesAsMemcachedDoes()
    {
        await AssertRepliesAsync(new MemcachedReferenceServer(Account), [
            ("get greeting\r\n", Unauthenticated),
            ("add k 0 0 5\r\n", Unauthenticated),
            ("hello\r\n", Unauthenticated),
            ("set k 0 0 5\r\nhello\r\n", "CLIENT_ERROR bad authentication token format\r\n"),
            ("set k 0 0 x\r\n", Unauthenticated),
            ("set auth 0 0 11\r\nalice wrong\r\n", "CLIENT_ERROR authentication failure\r\n"),
            ("quit\r\n", Unauthenticated),
            ("set auth 0 0 12\r\nalice s3cretXX", "CLIENT_ERROR bad command line termination\r\n"),
            ("set auth 0 0 5\r\nalice s3cret\r\n", Unauthenticated),
            ("set auth 0 0 14\r\nalice s3cret x\r\n", "STORED\r\n"),
        ]);
    }

    [TestMethod]
    public async Task ServeAsync_LinesThatArriveTogetherBeforeTheLogin_SendsOnlyTheLastRefusal()
    {
        MemcachedReferenceServer server = new(Account);

        Assert.AreEqual(Unauthenticated, await ServeAsync(server, "get a\r\nget b\r\n"));
        Assert.AreEqual(Unauthenticated, await ServeAsync(server, "add k 0 0 5\r\nhello\r\n"));
        Assert.AreEqual("STORED\r\n", await ServeAsync(server, "version\r\n" + Login));
    }

    [TestMethod]
    public async Task ServeAsync_Quit_SendsNothingAndReadsNoMore() =>
        Assert.AreEqual(string.Empty, await ServeAsync(new MemcachedReferenceServer(), "quit\r\n", "version\r\n"));

    [TestMethod]
    [DataRow(null, "set k 0 0 5\r\nhe", DisplayName = "inside a value")]
    [DataRow(Account, "set auth 0 0 12\r\nali", DisplayName = "inside a login")]
    [DataRow(null, "vers", DisplayName = "inside a line")]
    public async Task ServeAsync_TheClientClosesEarly_SendsNothing(string? account, string request) =>
        Assert.AreEqual(string.Empty, await ServeAsync(new MemcachedReferenceServer(account), request));

    [TestMethod]
    public async Task ServeAsync_NullConnection_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new MemcachedReferenceServer().ServeAsync(null!, CancellationToken.None));

    [TestMethod]
    [DataRow(false, DisplayName = "over TCP")]
    [DataRow(true, DisplayName = "over TLS")]
    public async Task ServeAsync_ACurlRun_IsServedAndItsBytesRecorded(bool isTls)
    {
        using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");
        MemcachedReferenceServer server = new(Account);
        ReferenceRoute route = isTls ? ReferenceRoute.Tls(11211, server, certificate) : ReferenceRoute.Tcp(11211, server);
        string url = $"{(isTls ? "https" : "http")}://localhost:11211/";

        // curl sends -X's text as it is, so its request starts with the login and two commands; quit ends the connection.
        CurlRunResult result = await UnmovingClockRun.RunAsync(InProcessCurl.RunAsync, [route], ["-sS", "-k", "--http0.9", "-X", Login + "version\r\nquit", url]);

        Assert.AreEqual(0, result.ExitCode, Encoding.Latin1.GetString(result.StandardError));
        Assert.AreEqual("STORED\r\nVERSION 1.6.39\r\n", Encoding.Latin1.GetString(result.StandardOutput));
        StringAssert.StartsWith(Encoding.Latin1.GetString(result.Exchanges.Single().ClientBytes), Login + "version\r\nquit / HTTP/1.1\r\n", StringComparison.Ordinal);
    }
    // Sends each request as one read, on one connection, and checks each reply.
    private static async Task AssertRepliesAsync(MemcachedReferenceServer server, IReadOnlyList<(string Request, string Reply)> cases)
    {
        string sent = await ServeAsync(server, [.. cases.Select(one => one.Request)]);

        Assert.AreEqual(string.Concat(cases.Select(one => one.Reply)), sent);
    }

    private static async Task<string> ServeAsync(MemcachedReferenceServer server, params string[] reads)
    {
        using ReadByReadStream stream = new(reads);

        await server.ServeAsync(new ReferenceConnection(stream, new WireExchange(11211, ReferenceTransport.Tcp)), CancellationToken.None);

        return Encoding.Latin1.GetString(stream.Sent.ToArray());
    }

    /// <summary>A connection whose reads give the client's bytes one request at a time, and which keeps what is written.</summary>
    private sealed class ReadByReadStream(IEnumerable<string> reads) : MemoryStream
    {
        private readonly Queue<byte[]> pending = new(reads.Select(Encoding.Latin1.GetBytes));

        private byte[] rest = [];

        internal MemoryStream Sent { get; } = new();

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (rest.Length == 0 && pending.TryDequeue(out byte[]? next))
            {
                rest = next;
            }

            int count = Math.Min(rest.Length, buffer.Length);
            rest.AsMemory(0, count).CopyTo(buffer);
            rest = rest[count..];
            return ValueTask.FromResult(count);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            Sent.WriteAsync(buffer, cancellationToken);
    }

    /// <summary>A clock a test moves by hand.</summary>
    private sealed class SteppedClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = new(2026, 12, 27, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
