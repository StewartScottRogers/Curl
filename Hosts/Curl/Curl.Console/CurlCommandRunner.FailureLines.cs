using Curl.Protocol.Abstractions;

namespace Curl.Console;

// Writing the failure lines of a transfer.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Tells whether <paramref name="result" /> has <c>curl: (N)</c> lines for <see cref="ReportAsync" /> to write:
    /// a failure with a message, other than an IPFS gateway failure, <see cref="IpfsQueryFailure" /> or
    /// a query that could not be set (<see cref="IsQueryRejection" />), which print their own lines.
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> when the result's failure lines are still to be written.</returns>
    private static bool HasFailureLinesToWrite(TransferResult result) =>
        result.ErrorMessage is not null && !IsIpfsGatewayFailure(result)
        && !ReferenceEquals(result, IpfsQueryFailure) && !IsQueryRejection(result);

    /// <summary>
    /// Tells whether <paramref name="result" /> ended a URL before curl numbered its
    /// transfer, so that <c>%{xfer_id}</c> prints <c>-1</c>: an IPFS gateway failure, a remote name
    /// asked of an IPFS URL, or a query of <c>-G</c> or <c>--url-query</c> that cannot be set (BL-7277).
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> when the transfer has no number.</returns>
    private static bool HasNoTransferNumber(TransferResult result) =>
        IsIpfsGatewayFailure(result) || ReferenceEquals(result, IpfsRemoteNameFailure) || ReferenceEquals(result, IpfsQueryFailure)
        || IsQueryRejection(result);

    /// <summary>
    /// Writes a failed transfer's <c>curl: (N) &lt;message&gt;</c> line, followed by curl's
    /// certificate help block for exit 60.
    /// </summary>
    /// <param name="result">The failed transfer's result, which carries a message.</param>
    /// <returns>A task that completes when the lines are flushed.</returns>
    private async Task WriteFailureLinesAsync(TransferResult result)
    {
        await WriteErrorLineAsync(FormatTransferErrorLine(result)).ConfigureAwait(false);
        if (result.ExitCode == CurlExitCode.PeerFailedVerification)
        {
            await WriteCertificateHelpBlockAsync().ConfigureAwait(false);
        }
    }
}
