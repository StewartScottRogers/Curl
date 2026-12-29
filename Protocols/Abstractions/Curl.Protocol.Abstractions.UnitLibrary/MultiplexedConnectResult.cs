namespace Curl.Protocol.Abstractions;

/// <summary>
/// The outcome of one
/// <see cref="IConnector.ConnectMultiplexedAsync(ConnectTarget, CancellationToken)" />: an
/// open QUIC connection, or the curl exit code and message that say why there is none
/// (ADR-0144).
/// </summary>
/// <remarks>
/// A result is built only through <see cref="Connected(IMultiplexedConnection, ConnectTimings?, IReadOnlyList{ReadOnlyMemory{byte}}?)" />,
/// <see cref="Failed(CurlExitCode, string)" /> and <see cref="RefusedBeforeOpening(CurlExitCode, string)" />, so a success
/// always carries a connection and a failure always carries an exit code other than
/// <see cref="CurlExitCode.Ok" />. The HTTP handler reads it for <c>--http3</c> and
/// <c>--http3-only</c>.
/// </remarks>
public sealed class MultiplexedConnectResult
{
    private MultiplexedConnectResult(
        IMultiplexedConnection? connection,
        CurlExitCode exitCode,
        string? errorMessage,
        ConnectTimings? timings,
        IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates)
    {
        Connection = connection;
        ExitCode = exitCode;
        ErrorMessage = errorMessage;
        Timings = timings;
        PeerCertificates = peerCertificates;
    }

    /// <summary>
    /// Gets the open connection, non-<see langword="null" /> exactly when
    /// <see cref="ExitCode" /> is <see cref="CurlExitCode.Ok" />. Ownership passes to the
    /// caller, which disposes it.
    /// </summary>
    public IMultiplexedConnection? Connection { get; }

    /// <summary>
    /// Gets <see cref="CurlExitCode.Ok" /> for a success, or the curl exit code a failure
    /// carries.
    /// </summary>
    public CurlExitCode ExitCode { get; }

    /// <summary>
    /// Gets the message curl prints for the failure, or <see langword="null" /> for a
    /// success.
    /// </summary>
    public string? ErrorMessage { get; }

    /// <summary>
    /// Gets whether the connector refused the connect before it opened or numbered a connection, so curl has none to report
    /// closing (ADR-1720).
    /// </summary>
    public bool IsRefusedBeforeOpening { get; private init; }

    /// <summary>
    /// Gets the points in time the connector recorded, with the QUIC handshake's end as
    /// both <see cref="ConnectTimings.Connected" /> and
    /// <see cref="ConnectTimings.TlsHandshakeCompleted" />; <see langword="null" /> when it
    /// recorded none or the connect failed.
    /// </summary>
    public ConnectTimings? Timings { get; }

    /// <summary>
    /// Gets the DER encoding of every certificate the server sent in the QUIC handshake, its own
    /// first, as <see cref="ConnectResult.PeerCertificates" /> gives a TCP connection's (ADR-1682);
    /// empty when the connector reported none, and for a failed connect except one <see cref="WithPeerCertificates" /> marked.
    /// </summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> PeerCertificates { get; }

    /// <summary>
    /// Returns a copy of this result with <see cref="PeerCertificates" /> set to <paramref name="peerCertificates" />, as
    /// <see cref="ConnectResult.WithPeerCertificates" /> does for a TCP connect refused after curl has listed the server's
    /// certificates (ADR-1713).
    /// </summary>
    /// <param name="peerCertificates">The DER of what the server sent, its own certificate first.</param>
    /// <returns>The copy.</returns>
    public MultiplexedConnectResult WithPeerCertificates(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates)
    {
        ArgumentNullException.ThrowIfNull(peerCertificates);
        return new MultiplexedConnectResult(Connection, ExitCode, ErrorMessage, Timings, peerCertificates)
        {
            IsRefusedBeforeOpening = IsRefusedBeforeOpening,
            IsTcpConnectedBeforeFailure = IsTcpConnectedBeforeFailure,
            ProxyConnectResponseCode = ProxyConnectResponseCode,
            ConnectReplyHeadersStored = ConnectReplyHeadersStored,
            ProxyConnectHeaderBytes = ProxyConnectHeaderBytes,
        };
    }

    /// <summary>
    /// Gets the status of the proxy's last reply to a CONNECT-UDP, as <see cref="ConnectResult.ProxyConnectResponseCode" />
    /// gives a CONNECT's; <c>0</c> when there was none.
    /// </summary>
    public int ProxyConnectResponseCode { get; private init; }

    /// <summary>
    /// Gets how many header lines the proxy's last reply to a CONNECT-UDP held, as
    /// <see cref="ConnectResult.ConnectReplyHeadersStored" /> gives a CONNECT's.
    /// </summary>
    public int ConnectReplyHeadersStored { get; private init; }

    /// <summary>
    /// Gets how many bytes the heads of all the proxy's replies to a CONNECT-UDP held, as
    /// <see cref="ConnectResult.ProxyConnectHeaderBytes" /> gives a CONNECT's.
    /// </summary>
    public long ProxyConnectHeaderBytes { get; private init; }

    /// <summary>
    /// Returns a copy of this result, a success or a failure, that carries what the proxy replied to the CONNECT-UDPs of
    /// the connect, which curl 8.24.0 gives as <c>%{http_connect}</c>, <c>%{num_headers}</c> and <c>%{size_header}</c>
    /// (measured, BL-7587).
    /// </summary>
    /// <param name="statusCode">The last reply's status, or <c>0</c>.</param>
    /// <param name="headersStored">How many header lines the last reply held.</param>
    /// <param name="headerBytes">How many bytes every reply head held.</param>
    /// <returns>The copy.</returns>
    public MultiplexedConnectResult WithConnectReply(int statusCode, int headersStored, long headerBytes) =>
        new(Connection, ExitCode, ErrorMessage, Timings, PeerCertificates)
        {
            IsRefusedBeforeOpening = IsRefusedBeforeOpening,
            IsTcpConnectedBeforeFailure = IsTcpConnectedBeforeFailure,
            ProxyConnectResponseCode = statusCode,
            ConnectReplyHeadersStored = headersStored,
            ProxyConnectHeaderBytes = headerBytes,
        };

    /// <summary>
    /// Gets whether a failed connect had its TCP connection to a proxy open when it failed, which curl 8.24.0 counts in
    /// <c>%{num_connects}</c> whatever the proxy replied (measured, BL-7598), as
    /// <see cref="ConnectResult.IsTcpConnectedBeforeFailure" /> says of a TCP connect.
    /// </summary>
    public bool IsTcpConnectedBeforeFailure { get; private set; }

    /// <summary>
    /// Returns a copy of this result with <see cref="IsTcpConnectedBeforeFailure" /> set to
    /// <paramref name="isTcpConnectedBeforeFailure" />, every other property as it is.
    /// </summary>
    /// <param name="isTcpConnectedBeforeFailure">Whether the TCP connection to the proxy was open when the connect failed.</param>
    /// <returns>The copy.</returns>
    public MultiplexedConnectResult WithTcpConnectedBeforeFailure(bool isTcpConnectedBeforeFailure)
    {
        var copy = (MultiplexedConnectResult)MemberwiseClone();
        copy.IsTcpConnectedBeforeFailure = isTcpConnectedBeforeFailure;
        return copy;
    }

    /// <summary>
    /// Creates the result of a successful QUIC connect.
    /// </summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="timings">The points in time the connector recorded, or <see langword="null" />.</param>
    /// <param name="peerCertificates">The DER of every certificate the server sent, its own first, or <see langword="null" /> when the connector does not report them.</param>
    /// <returns>A result whose <see cref="ExitCode" /> is <see cref="CurlExitCode.Ok" />.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="connection" /> is <see langword="null" />.
    /// </exception>
    public static MultiplexedConnectResult Connected(
        IMultiplexedConnection connection,
        ConnectTimings? timings,
        IReadOnlyList<ReadOnlyMemory<byte>>? peerCertificates = null)
    {
        ArgumentNullException.ThrowIfNull(connection);

        return new MultiplexedConnectResult(connection, CurlExitCode.Ok, null, timings, peerCertificates ?? []);
    }

    /// <summary>
    /// Creates the result of a failed resolve or QUIC handshake.
    /// </summary>
    /// <param name="exitCode">
    /// The curl exit code, such as <see cref="CurlExitCode.CouldntConnect" /> (7) or
    /// <see cref="CurlExitCode.QuicConnectError" /> (96).
    /// </param>
    /// <param name="errorMessage">The message curl prints for the failure.</param>
    /// <returns>A result with no <see cref="Connection" />.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="exitCode" /> is <see cref="CurlExitCode.Ok" />, which is not a failure.
    /// </exception>
    public static MultiplexedConnectResult Failed(CurlExitCode exitCode, string errorMessage)
    {
        if (exitCode == CurlExitCode.Ok)
        {
            throw new ArgumentOutOfRangeException(
                nameof(exitCode),
                exitCode,
                "A failed connect cannot report CurlExitCode.Ok; use MultiplexedConnectResult.Connected instead.");
        }

        return new MultiplexedConnectResult(null, exitCode, errorMessage, null, []);
    }

    /// <summary>
    /// Creates the result of a connect the connector refused before it opened anything.
    /// </summary>
    /// <param name="exitCode">The curl exit code, such as <see cref="CurlExitCode.UrlMalformat" /> (3).</param>
    /// <param name="errorMessage">The message curl prints for the refusal.</param>
    /// <returns>A result with no <see cref="Connection" /> and <see cref="IsRefusedBeforeOpening" /> set.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="exitCode" /> is <see cref="CurlExitCode.Ok" />, which is not a failure.
    /// </exception>
    public static MultiplexedConnectResult RefusedBeforeOpening(CurlExitCode exitCode, string errorMessage)
    {
        var failed = Failed(exitCode, errorMessage);
        return new MultiplexedConnectResult(null, failed.ExitCode, failed.ErrorMessage, null, []) { IsRefusedBeforeOpening = true };
    }

    /// <summary>
    /// Gives this result as a <see cref="ConnectResult" />: a success carries the session
    /// <paramref name="openSession" /> builds over <see cref="Connection" />, with
    /// <see cref="Timings" />, the connection's local endpoint, <see cref="PeerCertificates" /> and its ALPN protocol; a failure
    /// carries <see cref="ExitCode" />, <see cref="ErrorMessage" /> and <see cref="PeerCertificates" />, with <see cref="ConnectResult.ConnectionNumber" /> -1
    /// when <see cref="IsRefusedBeforeOpening" /> is set, and <see cref="IsTcpConnectedBeforeFailure" />. Both carry what the proxy replied to a CONNECT-UDP
    /// (<see cref="WithConnectReply" />).
    /// </summary>
    /// <param name="openSession">Builds the session over the connection, which it then owns.</param>
    /// <returns>The connect result.</returns>
    public ConnectResult ToConnectResult(Func<IMultiplexedConnection, IConnection> openSession)
    {
        ArgumentNullException.ThrowIfNull(openSession);

        return Connection is { } connection
            ? ConnectResult.Connected(
                openSession(connection),
                Timings,
                connection.LocalEndPoint as System.Net.IPEndPoint,
                ProxyConnectResponseCode,
                PeerCertificates,
                applicationProtocol: connection.ApplicationProtocol,
                connectReplyHeadersStored: ConnectReplyHeadersStored,
                proxyConnectHeaderBytes: ProxyConnectHeaderBytes)
            : ConnectResult.Failed(
                ExitCode,
                ErrorMessage!,
                timings: null,
                connectionNumber: IsRefusedBeforeOpening ? -1 : 0,
                ProxyConnectResponseCode,
                connectReplyHeadersStored: ConnectReplyHeadersStored,
                proxyConnectHeaderBytes: ProxyConnectHeaderBytes).WithPeerCertificates(PeerCertificates).WithTcpConnectedBeforeFailure(IsTcpConnectedBeforeFailure);
    }
}
