namespace Curl.Protocol.Abstractions;

/// <summary>
/// The outcome of one
/// <see cref="IDatagramConnector.OpenAsync(string, int, CancellationToken)" />: an open
/// datagram channel, or the curl exit code and message that say why there is none.
/// </summary>
/// <remarks>
/// A result is built only through <see cref="Opened(IDatagramChannel)" /> and
/// <see cref="Failed(CurlExitCode, string)" />, so a success always carries a channel and
/// a failure always carries an exit code other than <see cref="CurlExitCode.Ok" />.
/// </remarks>
public sealed class DatagramOpenResult
{
    private DatagramOpenResult(IDatagramChannel? channel, CurlExitCode exitCode, string? errorMessage)
    {
        Channel = channel;
        ExitCode = exitCode;
        ErrorMessage = errorMessage;
    }

    /// <summary>
    /// Gets the open channel, non-<see langword="null" /> exactly when
    /// <see cref="ExitCode" /> is <see cref="CurlExitCode.Ok" />. Ownership passes to the
    /// caller, which disposes it.
    /// </summary>
    public IDatagramChannel? Channel { get; }

    /// <summary>
    /// Gets <see cref="CurlExitCode.Ok" /> for a success, or the curl exit code a failure
    /// carries, such as <see cref="CurlExitCode.CouldntResolveHost" /> (6) or
    /// <see cref="CurlExitCode.CouldntConnect" /> (7).
    /// </summary>
    public CurlExitCode ExitCode { get; }

    /// <summary>
    /// Gets the message curl prints for the failure, or <see langword="null" /> for a
    /// success.
    /// </summary>
    public string? ErrorMessage { get; }

    /// <summary>
    /// Gets curl's number for the connection the open made, counted from <c>0</c> across the
    /// run with every other connection (ADR-0109): the <c>N</c> in <c>shutting down connection
    /// #N</c>. <c>0</c> unless <see cref="WithConnectionNumber(long)" /> gave it another.
    /// </summary>
    public long ConnectionNumber { get; private init; }

    /// <summary>
    /// Gets the host that did not resolve, which a <c>--connect-to</c> mapping may have made
    /// another than the one the open was asked for, or <see langword="null" /> unless
    /// <see cref="WithUnresolvedDestination(string, int, bool)" /> named one.
    /// </summary>
    public string? UnresolvedHost { get; private init; }

    /// <summary>
    /// Gets the port <see cref="UnresolvedHost" /> was resolved for, or <see langword="null" />
    /// when that is <see langword="null" />.
    /// </summary>
    public int? UnresolvedPort { get; private init; }

    /// <summary>
    /// Gets a value indicating whether a negative DNS cache entry, kept from earlier look-ups,
    /// failed the open without asking again: curl's <c>Negative DNS entry</c>.
    /// </summary>
    public bool IsNegativeDnsCacheEntry { get; private init; }

    /// <summary>
    /// Gets what the host resolved to, for curl's <c>Host ... was resolved.</c> lines, or
    /// <see langword="null" /> unless <see cref="WithResolution(DatagramResolution)" /> gave it.
    /// </summary>
    public DatagramResolution? Resolution { get; private init; }

    /// <summary>
    /// Returns this result with <paramref name="resolution" /> as its <see cref="Resolution" />,
    /// keeping everything else.
    /// </summary>
    /// <param name="resolution">What the host resolved to.</param>
    /// <returns>The result with the resolution.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resolution" /> is <see langword="null" />.</exception>
    public DatagramOpenResult WithResolution(DatagramResolution resolution)
    {
        ArgumentNullException.ThrowIfNull(resolution);

        return new(Channel, ExitCode, ErrorMessage)
        {
            ConnectionNumber = ConnectionNumber,
            UnresolvedHost = UnresolvedHost,
            UnresolvedPort = UnresolvedPort,
            IsNegativeDnsCacheEntry = IsNegativeDnsCacheEntry,
            Resolution = resolution,
        };
    }

    /// <summary>
    /// Returns this successful result with <paramref name="channel" /> in place of its channel, keeping
    /// everything else: the connection number and the <see cref="Resolution" />, for a connector that wraps the channel.
    /// </summary>
    /// <param name="channel">The channel that replaces the open one.</param>
    /// <returns>The result with the other channel.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="channel" /> is <see langword="null" />.</exception>
    public DatagramOpenResult WithChannel(IDatagramChannel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        return new(channel, ExitCode, ErrorMessage)
        {
            ConnectionNumber = ConnectionNumber,
            UnresolvedHost = UnresolvedHost,
            UnresolvedPort = UnresolvedPort,
            IsNegativeDnsCacheEntry = IsNegativeDnsCacheEntry,
            Resolution = Resolution,
        };
    }

    /// <summary>
    /// Returns this failed result with <paramref name="errorMessage" /> as its <see cref="ErrorMessage" />, keeping
    /// everything else, for a connector that knows more about the failure.
    /// </summary>
    /// <param name="errorMessage">The message curl prints for the failure.</param>
    /// <returns>The result with the other message.</returns>
    public DatagramOpenResult WithErrorMessage(string errorMessage) =>
        new(Channel, ExitCode, errorMessage)
        {
            ConnectionNumber = ConnectionNumber,
            UnresolvedHost = UnresolvedHost,
            UnresolvedPort = UnresolvedPort,
            IsNegativeDnsCacheEntry = IsNegativeDnsCacheEntry,
            Resolution = Resolution,
        };

    /// <summary>
    /// Returns this result with <paramref name="connectionNumber" /> as its
    /// <see cref="ConnectionNumber" />, keeping everything else.
    /// </summary>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    /// <returns>The numbered result.</returns>
    public DatagramOpenResult WithConnectionNumber(long connectionNumber) =>
        new(Channel, ExitCode, ErrorMessage)
        {
            ConnectionNumber = connectionNumber,
            UnresolvedHost = UnresolvedHost,
            UnresolvedPort = UnresolvedPort,
            IsNegativeDnsCacheEntry = IsNegativeDnsCacheEntry,
            Resolution = Resolution,
        };

    /// <summary>
    /// Returns this result naming the destination that did not resolve, keeping its channel,
    /// exit code, message and connection number.
    /// </summary>
    /// <param name="host">The host that did not resolve.</param>
    /// <param name="port">The port it was resolved for.</param>
    /// <param name="isNegativeDnsCacheEntry">Whether a negative DNS cache entry answered.</param>
    /// <returns>The result with the destination.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="host" /> is <see langword="null" />.</exception>
    public DatagramOpenResult WithUnresolvedDestination(string host, int port, bool isNegativeDnsCacheEntry)
    {
        ArgumentNullException.ThrowIfNull(host);

        return new(Channel, ExitCode, ErrorMessage)
        {
            ConnectionNumber = ConnectionNumber,
            UnresolvedHost = host,
            UnresolvedPort = port,
            IsNegativeDnsCacheEntry = isNegativeDnsCacheEntry,
            Resolution = Resolution,
        };
    }

    /// <summary>
    /// Creates the result of a successful open.
    /// </summary>
    /// <param name="channel">The open channel.</param>
    /// <returns>
    /// A result whose <see cref="ExitCode" /> is <see cref="CurlExitCode.Ok" /> and whose
    /// <see cref="ErrorMessage" /> is <see langword="null" />.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="channel" /> is <see langword="null" />, which would leave a success
    /// with nothing to send or receive on.
    /// </exception>
    public static DatagramOpenResult Opened(IDatagramChannel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        return new DatagramOpenResult(channel, CurlExitCode.Ok, null);
    }

    /// <summary>
    /// Creates the result of a failed resolve or open.
    /// </summary>
    /// <param name="exitCode">
    /// The curl exit code, such as <see cref="CurlExitCode.CouldntResolveHost" /> (6) or
    /// <see cref="CurlExitCode.CouldntConnect" /> (7).
    /// </param>
    /// <param name="errorMessage">The message curl prints for the failure.</param>
    /// <returns>A result with no <see cref="Channel" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="exitCode" /> is <see cref="CurlExitCode.Ok" />, which is not a
    /// failure; use <see cref="Opened(IDatagramChannel)" /> instead.
    /// </exception>
    public static DatagramOpenResult Failed(CurlExitCode exitCode, string errorMessage)
    {
        if (exitCode == CurlExitCode.Ok)
        {
            throw new ArgumentOutOfRangeException(
                nameof(exitCode),
                exitCode,
                "A failed open cannot report CurlExitCode.Ok; use DatagramOpenResult.Opened instead.");
        }

        return new DatagramOpenResult(null, exitCode, errorMessage);
    }
}
