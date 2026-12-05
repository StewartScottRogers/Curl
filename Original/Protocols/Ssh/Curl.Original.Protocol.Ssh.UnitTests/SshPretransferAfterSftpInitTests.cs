using System.Net;
using System.Text;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ssh;

/// <summary>
/// Pins that an sftp transfer's <c>%{time_pretransfer}</c> is stamped after the SFTP subsystem
/// is initialized, not at login (BL-6406, fitness finding STD-269): curl 8.22.0 prints
/// <c>ac=0.049 pt=0.175 st=0.176</c> for a download, with <c>pt</c> well after <c>ac</c>.
/// </summary>
[TestClass]
public sealed class SshPretransferAfterSftpInitTests
{
    [TestMethod]
    public async Task ExecuteAsync_SftpDownload_StampsPretransferAfterTheSubsystemStarts()
    {
        InMemorySshServer server = new("tester", "secret");
        server.Files["/data/hello.txt"] = "hello"u8.ToArray();
        EventCountingClock clock = new(server);

        SshProtocolHandler handler = new(
            server,
            new InMemoryKeyFileSystem(new Dictionary<string, string>()),
            SshAlgorithmPreferences.OpenSslReference,
            Encoding.UTF8,
            new SystemSshRandomSource(),
            new SystemSshEphemeralKeySource(),
            Environment.GetEnvironmentVariable,
            new UnreachableSshAgent());
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("sftp://files.example/data/hello.txt"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("tester", "secret"),
            TimeProvider = clock,
        });
        await server.WhenSessionsEndAsync();

        Assert.IsTrue(result.IsSuccess);
        long pretransfer = result.Report!.Timings!.RequestReady!.Value;
        IReadOnlyList<string> seen = clock.EventsAt[pretransfer];
        Assert.Contains("subsystem sftp", seen, "the server had started the SFTP subsystem when pretransfer was stamped");
        Assert.IsGreaterThan(result.Report.Timings.Connect!.TlsHandshakeCompleted!.Value, pretransfer);
    }

    // A clock one tick further on at every reading, remembering what the server had recorded at each.
    private sealed class EventCountingClock(InMemorySshServer server) : TimeProvider
    {
        private long now;

        public Dictionary<long, IReadOnlyList<string>> EventsAt { get; } = [];

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            long stamp = Interlocked.Add(ref now, TimeSpan.TicksPerMillisecond);
            lock (EventsAt)
            {
                EventsAt[stamp] = server.Events;
            }

            return stamp;
        }
    }
}
