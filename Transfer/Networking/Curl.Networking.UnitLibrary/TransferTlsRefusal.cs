using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// What TLS refused in a read of the transfer that runs now, such as a malformed session ticket, so that the transfer can end
/// with it whatever its protocol made of the failed read. curl gives a refused message the TLS library's exit code and text in
/// every protocol (measured with curl 8.24.0 for <c>imaps</c>, <c>pop3s</c>, <c>smtps</c>, <c>ftps</c>, <c>gophers</c>,
/// <c>wss</c> and <c>mqtts</c>, BL-7432, ADR-1993), while a protocol handler sees an <see cref="IOException" />.
/// </summary>
/// <remarks>
/// The watch travels with the asynchronous flow, as <see cref="UnrepeatableOutput" /> does, so it holds for each connection the
/// transfer reads, one upgraded in place included, and never for one of another transfer that runs beside it.
/// </remarks>
public sealed class TransferTlsRefusal
{
    private static readonly AsyncLocal<TransferTlsRefusal?> Watching = new();

    private volatile MissingCloseNotifyException? _refusal;

    private TransferTlsRefusal()
    {
    }

    /// <summary>Watches the TLS reads of the calling asynchronous method, until it returns.</summary>
    /// <returns>The watch, which <see cref="NameIn" /> asks once the transfer has ended.</returns>
    public static TransferTlsRefusal Watch()
    {
        TransferTlsRefusal watch = new();
        Watching.Value = watch;
        return watch;
    }

    /// <summary>Notes that TLS refused what a read received, for the transfer that runs now; without a watch it notes nothing.</summary>
    /// <param name="refusal">The exception the read fails with, which holds curl's exit code and text.</param>
    /// <returns><paramref name="refusal" />, for the caller to throw.</returns>
    internal static MissingCloseNotifyException Note(MissingCloseNotifyException refusal)
    {
        if (Watching.Value is { } watch)
        {
            watch._refusal = refusal;
        }

        return refusal;
    }

    /// <summary>
    /// Gives a failed receive the exit code and the text of what TLS refused, and a failed send the text alone: curl's Schannel
    /// build ends with exit 55 and that text when a send is what meets the refused message (measured, ADR-1993).
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns>The result to report: <paramref name="result" /> when TLS refused nothing or the transfer ended another way.</returns>
    public TransferResult NameIn(TransferResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return (_refusal, result.ExitCode) switch
        {
            ({ } refusal, CurlExitCode.RecvError) => result with { ExitCode = refusal.ExitCode, ErrorMessage = refusal.Message },
            ({ } refusal, CurlExitCode.SendError) => result with { ErrorMessage = refusal.Message },
            _ => result,
        };
    }
}
