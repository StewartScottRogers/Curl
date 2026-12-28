using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp.Fakes;

/// <summary>
/// An <see cref="IConnector" /> that answers each connect with the next of
/// <paramref name="results" />, in order, and records every target it was asked for:
/// the first is the control connection, the second the data connection.
/// </summary>
/// <param name="results">The result of each connect, in order.</param>
public sealed class QueuedConnector(params ConnectResult[] results) : IConnector
{
    /// <summary>
    /// Gets every target asked for, in order, without its events and what <c>--connect-to</c> is
    /// matched against, so a test compares the host, port, TLS and proxy; what a connect reports on
    /// its events is driven by <see cref="DataConnectReports" />.
    /// </summary>
    public List<ConnectTarget> Targets { get; } = [];

    /// <summary>Gets each target's <see cref="ConnectTarget.ConnectToMatch" />, in order.</summary>
    public List<(string Host, int Port)?> ConnectToMatches { get; } = [];

    /// <summary>
    /// Gets what the data connection's connect reports on its target's events before it
    /// answers, as <c>TcpConnector</c> reports curl's <c>-v</c> lines; nothing when <see langword="null" />.
    /// </summary>
    public Action<ITransferEvents>? DataConnectReports { get; init; }

    private readonly Lock gate = new();

    /// <inheritdoc />
    public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        int position;
        lock (gate)
        {
            Targets.Add(target with { Events = NoTransferEvents.Instance, ConnectToMatch = null });
            ConnectToMatches.Add(target.ConnectToMatch);
            position = Targets.Count;
        }

        if (position == 2)
        {
            DataConnectReports?.Invoke(target.Events);
        }

        return ValueTask.FromResult(results[position - 1]);
    }
}
