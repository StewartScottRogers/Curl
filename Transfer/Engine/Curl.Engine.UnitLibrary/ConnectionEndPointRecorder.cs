using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Remembers the end points of the first connection a transfer opens, as the recording
/// connectors report them, and puts them on the transfer's report when its handler left them
/// out, the source of <c>%{local_ip}</c>, <c>%{local_port}</c>, <c>%{remote_ip}</c> and
/// <c>%{remote_port}</c> for every scheme (ADR-0119).
/// </summary>
/// <remarks>
/// The first connection is the one curl 8.21.0 reports: for FTP the control connection, not
/// the data connection opened after it (measured, BL-515 Notes). A connection through a Unix
/// domain socket has no address or ports, so it is reported as
/// <see cref="TransferReport.UnixSocketRemoteIp" /> alone (measured, BL-793 Notes). One
/// recorder serves all the run's transfers, the parallel ones of <c>-Z</c> too; <see cref="EndPointReportingProtocolHandler" />
/// clears it before each. Its units live in one file each: the first connection's end points
/// (<c>ConnectionEndPointRecorder.EndPoints.cs</c>), the failed connect's error numbers
/// (<c>.OsErrno.cs</c>), what each transfer has recorded of its own (<c>.PerTransfer.cs</c>), the CONNECT replies (<c>.ProxyConnect.cs</c>), the failed TLS handshake (<c>.FailedHandshake.cs</c>) and the earlier redirect hop (<c>.EarlierHop.cs</c>).
/// </remarks>
internal sealed partial class ConnectionEndPointRecorder
{
    /// <summary>
    /// Gets the clock of the transfer now running, which stamps when a datagram channel opened so the stamp is on the
    /// same clock as the transfer's start and end (BL-5535); <see cref="EndPointReportingProtocolHandler" /> sets it from the transfer's context.
    /// </summary>
    internal TimeProvider TransferClock
    {
        get => Current.TransferClock;
        set => Current.TransferClock = value;
    }

    /// <summary>
    /// Forgets what the previous transfer recorded, or - for a redirect's next hop - sets it aside as the earlier hop's,
    /// which a hop that fails before it connects reports in its place as libcurl 8.22.0 keeps them (BL-3314). A
    /// redirect's hop also keeps the CONNECT status, which a hop reusing the tunnel reports as curl does (STD-393).
    /// </summary>
    /// <param name="followingRedirect">Whether the transfer about to run is a redirect's next hop.</param>
    internal void Clear(bool followingRedirect = false)
    {
        recordings.Value = followingRedirect ? Current.ForNextHop() : new TransferRecording();
    }

    /// <summary>
    /// Puts the recorded end points on <paramref name="result" />'s report when the handler
    /// reported neither end point itself; a handler that reported them, as the HTTP handler
    /// does, keeps its own.
    /// </summary>
    /// <param name="result">The transfer's result, as its handler returned it.</param>
    /// <param name="handlerCountsConnections">
    /// Whether the handler counted the connections on its own report, as the HTTP handler does: a 0 there is a transfer
    /// that reused a connection, not one to count the connection another transfer of a parallel run opened through this
    /// shared recorder (BL-5337).
    /// </param>
    /// <returns>
    /// <paramref name="result" /> with the recorded end points on its report; a result without
    /// a report gets one carrying only the end points and <see cref="TransferResult.BytesTransferred" />
    /// as its <see cref="TransferReport.DownloadSize" />, which <c>%{size_download}</c> printed
    /// without a report. <paramref name="result" /> itself when nothing was recorded or the
    /// handler reported an end point.
    /// </returns>
    internal TransferResult ReportOn(TransferResult result, bool handlerCountsConnections = false)
    {
        RememberResponseCode(result);
        TransferResult withEndPoints = WithEndPoints(WithUsedProxy(WithProxyConnect(WithConnectFailure(result))));
        return WithEarlierHop(WithConnectionCount(withEndPoints, handlerCountsConnections));
    }
}
