using Curl.Protocol.Abstractions;

namespace Curl.Console;

// Taking the connection ID of each connection a transfer uses.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Gives a finished transfer its <c>%{conn_id}</c>: the next connection number when it
    /// <see cref="UsedAConnection" />, else <see cref="NoConnectionId" />.
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns>The number <c>%{conn_id}</c> prints.</returns>
    private long TakeConnectionId(TransferResult result) =>
        UsedAConnection(result) && !Running.HasNoConnectionSchemeOrReferer ? Running.ConnectionIdAfter(result) ?? transferPerformer.TakeConnectionId() : NoConnectionId;

    /// <summary>
    /// Gives what takes <paramref name="state" />'s <c>%{conn_id}</c>: the run's next connection number, kept on the
    /// state, when it holds none yet; the one it holds otherwise.
    /// </summary>
    /// <param name="state">The running transfer.</param>
    /// <returns>The taker.</returns>
    private Func<long> ConnectionIdTakerFor(RunningTransferState state) =>
        () => state.ConnectionId ??= transferPerformer.TakeConnectionId();
}
