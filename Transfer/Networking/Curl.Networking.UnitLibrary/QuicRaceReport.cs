using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// What the attempts of one <see cref="QuicAddressRace" /> share so that curl's closing lines are
/// written once: how many addresses have yet to fail, and the timeout once one attempt has
/// reported it.
/// </summary>
/// <param name="addressCount">How many addresses the race has.</param>
internal sealed class QuicRaceReport(int addressCount)
{
    private readonly Lock _gate = new();
    private readonly int _addressCount = addressCount;
    private int _unfailed = addressCount;
    private MultiplexedConnectResult? _timedOut;

    /// <summary>Gets a value indicating whether an attempt has failed on its own.</summary>
    public bool HasFailure => Volatile.Read(ref _unfailed) < _addressCount;

    /// <summary>Counts a failed attempt.</summary>
    /// <returns><see langword="true" /> when no address is left that has not failed.</returns>
    public bool CountFailure() => Interlocked.Decrement(ref _unfailed) == 0;

    /// <summary>Reports the connect's timeout once, however many attempts it ends.</summary>
    /// <param name="report">Writes the timeout's lines and gives its result; run by the first caller only.</param>
    /// <returns>The first caller's result.</returns>
    public MultiplexedConnectResult TimeOutOnce(Func<MultiplexedConnectResult> report)
    {
        lock (_gate)
        {
            return _timedOut ??= report();
        }
    }
}
