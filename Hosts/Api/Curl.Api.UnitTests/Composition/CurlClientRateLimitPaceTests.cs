using Curl.Api.Options;
using Curl.Engine;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Composition;
using Curl.Protocol.Abstractions;

namespace Curl.Api.Composition;

// --ratelimit-pace through Curl.Api (BL-6732, ADR-1629): the Surly book's origin allows 2 requests per 3-second window.
// Each request is run as the client's engine runs it - the client's hook activation asked for the request's hooks, the
// handler put through them - over an in-process origin on a fake clock, so nothing is sent and nothing waits.
[TestClass]
public sealed class CurlClientRateLimitPaceTests
{
    private static readonly Dictionary<string, string> Pace = new() { ["ratelimit-pace"] = string.Empty };

    [TestMethod]
    public async Task ThreeRequestsOnOneClient_TheThirdIsHeldUntilTheWindowResets_AndAllGet200()
    {
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [], ExtensionHookActivation.Registered);
        SteppingClock clock = new();
        TwoPerThreeSecondsOrigin origin = new(clock);

        int[] codes = [await SendAsync(client.ExtensionHooks, origin, clock), await SendAsync(client.ExtensionHooks, origin, clock), await SendAsync(client.ExtensionHooks, origin, clock)];

        CollectionAssert.AreEqual(new[] { 200, 200, 200 }, codes);
        CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(3) }, clock.Waits.ToArray());
    }

    [TestMethod]
    public async Task ThreeRequestsWithAHookPerRequest_TheThirdGoesIntoTheUsedUpQuota_AsTheReportSaw()
    {
        SteppingClock clock = new();
        TwoPerThreeSecondsOrigin origin = new(clock);

        int[] codes = [await SendAsync(ExtensionHookActivation.Registered, origin, clock), await SendAsync(ExtensionHookActivation.Registered, origin, clock), await SendAsync(ExtensionHookActivation.Registered, origin, clock)];

        CollectionAssert.AreEqual(new[] { 200, 200, 429 }, codes);
        Assert.IsEmpty(clock.Waits);
    }

    [TestMethod]
    public async Task TwoClients_DoNotShareTheirHolds()
    {
        await using CurlClient first = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [], ExtensionHookActivation.Registered);
        await using CurlClient second = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [], ExtensionHookActivation.Registered);
        SteppingClock clock = new();
        TwoPerThreeSecondsOrigin origin = new(clock);

        _ = await SendAsync(first.ExtensionHooks, origin, clock);
        _ = await SendAsync(first.ExtensionHooks, origin, clock);

        Assert.AreEqual(429, await SendAsync(second.ExtensionHooks, origin, clock));
        Assert.IsEmpty(clock.Waits);
    }

    [TestMethod]
    public void ForOneClient_ReplacesOnlyThePaceActivator_WithOneHookForEveryTransfer()
    {
        ExtensionHookActivation client = ExtensionHookActivation.Registered.ForOneClient();

        ITransferHook paceOfOne = PaceHookOf(client.HooksFor(Transfer(Pace)));
        ITransferHook paceOfAnother = PaceHookOf(client.HooksFor(Transfer(Pace)));

        Assert.AreSame(paceOfOne, paceOfAnother);
        Assert.AreNotSame(PaceHookOf(ExtensionHookActivation.Registered.HooksFor(Transfer(Pace))), PaceHookOf(ExtensionHookActivation.Registered.HooksFor(Transfer(Pace))));
        Assert.AreNotSame(paceOfOne, PaceHookOf(ExtensionHookActivation.Registered.ForOneClient().HooksFor(Transfer(Pace))));
    }

    [TestMethod]
    public void ForOneClient_KeepsActivatorsThatAreNotThePaces()
    {
        int asked = 0;
        ExtensionHookActivation activation = new([_ => { asked++; return null; }], [], [], []);

        EngineExtensionHooks hooks = activation.ForOneClient().HooksFor(Transfer(Pace));

        Assert.AreEqual(1, asked);
        UnusedHandler handler = new();
        Assert.AreSame(handler, hooks.HandlerHooks!(handler));
    }

    [TestMethod]
    public async Task ForOneClient_ConcurrentRequestsAfterTheQuotaIsUsedUp_AreAllHeld()
    {
        ExtensionHookActivation client = ExtensionHookActivation.Registered.ForOneClient();
        SteppingClock clock = new();
        TwoPerThreeSecondsOrigin origin = new(clock);
        _ = await SendAsync(client, origin, clock);
        _ = await SendAsync(client, origin, clock);
        clock.Advance(TimeSpan.FromSeconds(1));

        int[] codes = await Task.WhenAll(SendAsync(client, origin, clock), SendAsync(client, origin, clock));

        CollectionAssert.AreEqual(new[] { 200, 200 }, codes);
        Assert.IsNotEmpty(clock.Waits);
    }

    private static async Task<int> SendAsync(ExtensionHookActivation hooks, TwoPerThreeSecondsOrigin origin, SteppingClock clock)
    {
        IProtocolHandler handler = hooks.HooksFor(Transfer(Pace)).HandlerHooks!(origin);
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("http://127.0.0.1:8080/limited"),
            Output = new MemoryStream(),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions(),
            TimeProvider = clock,
        });
        return result.Report!.ResponseCode;
    }

    private static ITransferHook PaceHookOf(EngineExtensionHooks hooks)
    {
        IProtocolHandler wrapped = hooks.HandlerHooks!(new UnusedHandler());
        IReadOnlyList<ITransferHook> transferHooks = (IReadOnlyList<ITransferHook>)wrapped.GetType()
            .GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Single(field => field.FieldType == typeof(IReadOnlyList<ITransferHook>))
            .GetValue(wrapped)!;
        return transferHooks.Single(hook => hook.GetType().Name == "RateLimitTransferHook");
    }

    private static EngineExtensionTransfer Transfer(Dictionary<string, string> values) =>
        new(new EasyOptions { ExtensionOptions = values }, new UnusedConnector(), new UnusedListener());

    /// <summary>
    /// The Surly book's API: 2 requests per 3-second window, the window starting at its first request; it answers
    /// <c>RateLimit-Policy: "default";q=2;w=3</c> and the quota left, and 429 to a request past the quota.
    /// </summary>
    private sealed class TwoPerThreeSecondsOrigin(TimeProvider clock) : IProtocolHandler
    {
        private readonly Lock gate = new();
        private DateTimeOffset windowStart = DateTimeOffset.MinValue;
        private int used;

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            lock (gate)
            {
                DateTimeOffset now = clock.GetUtcNow();
                if (now - windowStart >= TimeSpan.FromSeconds(3))
                {
                    windowStart = now;
                    used = 0;
                }

                long reset = (long)Math.Ceiling((windowStart + TimeSpan.FromSeconds(3) - now).TotalSeconds);
                int code = used < 2 ? 200 : 429;
                used = Math.Min(used + 1, 2);
                return ValueTask.FromResult(TransferResult.Success(0) with
                {
                    Report = new TransferReport
                    {
                        ResponseCode = code,
                        ResponseHeaders =
                        [
                            new("RateLimit-Policy", "\"default\";q=2;w=3"),
                            new("RateLimit", $"\"default\";r={2 - used};t={reset}"),
                        ],
                    },
                });
            }
        }
    }

    /// <summary>A fake clock that moves forward by each timer's due time as the timer is created and fires it at once, recording the wait.</summary>
    private sealed class SteppingClock : TimeProvider
    {
        private readonly Lock gate = new();
        private readonly List<TimeSpan> waits = [];
        private DateTimeOffset now = new(2026, 12, 11, 17, 20, 0, TimeSpan.Zero);

        public IReadOnlyList<TimeSpan> Waits
        {
            get
            {
                lock (gate)
                {
                    return [.. waits];
                }
            }
        }

        public void Advance(TimeSpan by)
        {
            lock (gate)
            {
                now += by;
            }
        }

        public override DateTimeOffset GetUtcNow()
        {
            lock (gate)
            {
                return now;
            }
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            lock (gate)
            {
                waits.Add(dueTime);
            }

            Advance(dueTime);
            ThreadPool.QueueUserWorkItem(_ => callback(state));
            return new FiredTimer();
        }

        private sealed class FiredTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class UnusedHandler : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) =>
            throw new AssertFailedException("The test's unused handler is never run.");
    }

    private sealed class UnusedConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The test's connector is never asked.");
    }

    private sealed class UnusedListener : IConnectionListener
    {
        public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The test's listener is never asked.");
    }
}
