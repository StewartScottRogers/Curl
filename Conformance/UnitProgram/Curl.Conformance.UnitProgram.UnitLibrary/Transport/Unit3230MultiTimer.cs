using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.Options;
using Curl.Api.Options.Behaviour;
using Curl.Conformance.UnitProgram.Hashes;
using Curl.Conformance.UnitProgram.Limits;
using Curl.Engine;

namespace Curl.Conformance.UnitProgram.Transport;

/// <summary>
/// The port of curl 8.23.0's <c>tests/unit/unit3230.c</c>: when <c>CURLMOPT_TIMERFUNCTION</c> is called, here the engine's
/// multi handle (<see cref="ManagedCurlEngine.CreateMulti" />) over a clock that stands still. The C program sets an expiry
/// on the admin handle and calls <c>Curl_update_timer</c>; Curl has no admin handle, so the expiry is the
/// <c>CURLOPT_TIMEOUT</c> of a transfer held running in the handle (<see cref="HeldEasyTransfer" />), and a timer update is
/// a socket action. The checks, in the C program's order: a handle with no transfer never calls back; adding a transfer
/// tells a first timeout, not below 0 (curl 8.22.0 tells 0 for every handle it adds); starting it with a 600 s limit tells
/// 600000; a second action with nothing changed tells the same offset again (the forced refresh); a limit of 1200 s tells
/// more than the one before; removing the transfer tells -1; a further action with no timeout tells nothing; a transfer not
/// yet started tells 0, and removing it -1. Seven values are told in all, in the order checked; a
/// check that fails writes its message to standard error and counts one failure.
/// </summary>
public sealed class Unit3230MultiTimer : IUnitProgram
{
    private const int TimerCalls = 7;

    /// <inheritdoc />
    public string ProgramName => "unit3230";

    /// <inheritdoc />
    public async Task<UnitProgramResult> RunAsync(UnitProgramContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        UnitChecks checks = new(context.StandardError, ProgramName);
        List<long> told = [];
        await using ManagedCurlEngine engine = new(new SteppedTimeProvider(), null);
        await using IMultiTransfer multi = engine.CreateMulti();
        multi.Options = new MultiOptions
        {
            Timer = timeoutMilliseconds =>
            {
                told.Add(timeoutMilliseconds);
                return 0;
            },
        };

        await ActAsync(multi, cancellationToken).ConfigureAwait(false);
        checks.FailUnless(told.Count == 0, "callback invoked without a timeout");

        HeldEasyTransfer running = new() { Options = WithTimeout(600) };
        checks.FailUnless(multi.Add(running) == CurlMultiCode.Ok, "adding the transfer failed");
        checks.FailUnless(told.Count == 1, "adding a transfer did not invoke callback");

        await ActAsync(multi, cancellationToken).ConfigureAwait(false);
        checks.FailUnless(told.Count == 2, "setting timer did not invoke callback");
        await ActAsync(multi, cancellationToken).ConfigureAwait(false);
        checks.FailUnless(told.Count == 3, "timer refresh did not invoke callback");

        running.Options = WithTimeout(1200);
        await ActAsync(multi, cancellationToken).ConfigureAwait(false);
        checks.FailUnless(told.Count == 4, "replacing timer did not invoke callback");

        checks.FailUnless(multi.Remove(running) == CurlMultiCode.Ok, "removing the transfer failed");
        await ActAsync(multi, cancellationToken).ConfigureAwait(false);
        await ActAsync(multi, cancellationToken).ConfigureAwait(false);
        checks.FailUnless(told.Count == 5, "clearing timer did not invoke callback exactly once");

        HeldEasyTransfer waiting = new();
        multi.Add(waiting);
        multi.Remove(waiting);
        await ActAsync(multi, cancellationToken).ConfigureAwait(false);
        checks.FailUnless(told.Count == TimerCalls, "wrong timer callback count");
        CheckValues(checks, told);
        return checks.Result;
    }

    private static void CheckValues(UnitChecks checks, List<long> told)
    {
        long[] seen = [.. told, .. new long[Math.Max(0, TimerCalls - told.Count)]];
        checks.FailUnless(seen[0] >= 0, "wrong initial timeout");
        checks.FailUnless(seen[1] == 600000, "wrong first timeout");
        checks.FailUnless(seen[2] == seen[1], "timer refresh changed expiry offset");
        checks.FailUnless(seen[3] > seen[2], "wrong replacement timeout");
        checks.FailUnless(seen[4] == -1, "wrong cleared timeout");
        checks.FailUnless(seen[5] == 0, "wrong zero timeout");
        checks.FailUnless(seen[6] == -1, "wrong zero timeout clear");
    }

    private static Task<(CurlMultiCode Code, int RunningTransfers)> ActAsync(IMultiTransfer multi, CancellationToken cancellationToken) =>
        multi.SocketActionAsync(CurlMultiSockets.Timeout, CurlSocketSelect.None, cancellationToken).AsTask();

    private static EasyOptions WithTimeout(int seconds) =>
        new() { Transfer = new EasyTransferOptions { Timeout = TimeSpan.FromSeconds(seconds) } };
}
