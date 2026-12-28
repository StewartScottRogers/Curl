using Curl.Conformance.SshServer;
using Curl.Protocol.Abstractions;
using static Curl.Extension.SshJump.SshJumpConnectorTests;
using static Curl.Extension.SshJump.InMemoryJumpHost;

namespace Curl.Extension.SshJump;

/// <summary>A jump connection disposed when the jump host has gone silent (BL-7552, ADR-2031).</summary>
[TestClass]
public sealed class SshJumpConnectionCloseTests
{
    private static readonly SshJumpHost JumpHost = new(SshServerClientAccount.User, SshServerClientAccount.Password, "jump.example", 22);

    [TestMethod]
    [DataRow(false, 1, DisplayName = "the target answered what was written")]
    [DataRow(true, 10, DisplayName = "written data is unanswered")]
    public async Task DisposeAsync_JumpHostSilent_EndsAfterTheLimit(bool writeLast, int seconds)
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        TaskCompletionSource silence = new();
        InMemoryJumpHost jump = new(async (transport, _) =>
        {
            await transport.WritePacketAsync(Confirmation(), CancellationToken.None);
            await transport.WritePacketAsync((byte[])[94, .. UInt32(0), .. String("ok")], CancellationToken.None);
            await silence.Task;
        });
        FiredByHandTimeProvider clock = new();
        ConnectResult result = await new SshJumpConnector(JumpHost, jump, home.Services, timeProvider: clock)
            .ConnectAsync(new ConnectTarget("target.example", 80, UseTls: false), CancellationToken.None);
        IConnection connection = result.Connection!;
        await connection.WriteAsync("request"u8.ToArray(), CancellationToken.None);
        await connection.ReadAsync(new byte[2], CancellationToken.None);
        if (writeLast)
        {
            await connection.WriteAsync("upload"u8.ToArray(), CancellationToken.None);
        }

        Task disposing = connection.DisposeAsync().AsTask();
        bool endedEarly = disposing.IsCompleted;
        clock.Fire();
        await disposing;
        silence.SetResult();

        Assert.IsFalse(endedEarly);
        Assert.AreEqual(TimeSpan.FromSeconds(seconds), clock.DueTime);
    }

    // A clock whose one timer fires when the test says so.
    private sealed class FiredByHandTimeProvider : TimeProvider
    {
        private TimerCallback? callback;
        private object? state;

        public TimeSpan DueTime { get; private set; }

        public void Fire() => callback!(state);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            (this.callback, this.state, DueTime) = (callback, state, dueTime);
            return new NothingToStop();
        }

        private sealed class NothingToStop : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
