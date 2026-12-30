using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

internal sealed partial class ConnectionEndPointRecorder
{
    /// <summary>Remembers the status code <paramref name="result" />'s report carries, for the next hop.</summary>
    private void RememberResponseCode(TransferResult result) => Current.ResponseCode = result.Report?.ResponseCode ?? 0;

    /// <summary>
    /// Puts the earlier redirect hop's status code and end points on the report of a hop that failed before it connected;
    /// a hop whose connect opened a TCP connection first, as a refused CONNECT does, reports no status (STD-455).
    /// </summary>
    private TransferResult WithEarlierHop(TransferResult result)
    {
        if (Current.ConnectionRecorded || Current.FailedRemoteEndPoint is not null || result.IsSuccess || Current.EarlierRemoteEndPoint is null)
        {
            return result;
        }

        TransferReport report = result.Report ?? new TransferReport { DownloadSize = result.BytesTransferred };
        return result with
        {
            Report = report with { ResponseCode = Current.EarlierResponseCode, LocalEndPoint = Current.EarlierLocalEndPoint, RemoteEndPoint = Current.EarlierRemoteEndPoint },
        };
    }
}
