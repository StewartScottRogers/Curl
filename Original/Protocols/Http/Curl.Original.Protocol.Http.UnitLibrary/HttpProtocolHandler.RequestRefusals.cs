using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that refuses a request, before it is sent, that curl cannot build.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Fails a request whose <c>-z</c> time curl 8.21.0 on Windows cannot write into its header
    /// (<see cref="HttpTimeConditionLimit" />): exit 43 before any byte is sent, the connection
    /// left intact, as measured (BL-381 Notes).
    /// </summary>
    private static HttpAttemptOutcome TimeValueRefused(HttpRequestPlan plan, ConnectResult connect)
    {
        TransferReport report = new()
        {
            UsedProxy = plan.Options.ForwardProxy is not null,
            LocalEndPoint = connect.LocalEndPoint,
            Timings = new TransferTimings(plan.Started, connect.Timings, null, null, null, plan.Context.TimeProvider.GetTimestamp()),
        };
        TransferResult refused = TransferResult.Failure(CurlExitCode.BadFunctionArgument, HttpTimeConditionLimit.InvalidTimeValue) with { Report = report };
        return new HttpAttemptOutcome(refused, null, KeepsAlive: true);
    }
}
