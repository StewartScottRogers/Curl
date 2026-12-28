using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Passes every event on to <paramref name="inner" /> unchanged, except the handler's write-failure info line
/// (<c>Failure writing output to destination</c>, or <c>client returned ERROR on write of</c> for a header line)
/// once the <c>-o</c> file could not be opened:
/// curl 8.22.0 writes that line only for a write callback that took fewer bytes than it was given, and
/// for the tool's failed open it writes its <c>Warning: Failed to open the file</c> line and then
/// <c>* client returned ERROR on write of N bytes</c>, N being the size of the write the file refused
/// (measured 2026-10-28 with <c>-v -o nodir/x.txt file:///...</c>, BL-3951, CGR-088). The warning is
/// written to <paramref name="warningOutput" /> just before the info line, in curl's order, and is then
/// no longer held for the end of the transfer. A write the file or standard output could not flush under <c>-N</c> gets
/// curl's line too (<see cref="FailedOutputStdioBuffer" />, BL-7533).
/// </summary>
/// <param name="inner">The transfer's own events.</param>
/// <param name="state">The running transfer whose <c>-o</c> file, or standard output without one, is asked.</param>
/// <param name="warningOutput">Where the warning goes, or <see langword="null" /> when <c>-s</c> hides it.</param>
/// <param name="terminalColumns">The terminal width the warning is wrapped at (<see cref="WarningLineWrapper" />).</param>
internal sealed class OutputFailureTransferEvents(ITransferEvents inner, RunningTransferState state, Stream? warningOutput, int terminalColumns) : ITransferEvents
{
    private const string HandlersWriteFailure = "Failure writing output to destination, passed ";

    /// <summary>The line a handler already writes for a failed header write, which the pending warning precedes.</summary>
    private const string HandlersHeaderWriteFailure = "client returned ERROR on write of ";

    /// <inheritdoc />
    public void ReportInfo(string text) => inner.ReportInfo(ClientWriteErrorFor(text) ?? text);

    /// <summary>
    /// Gives curl's line for <paramref name="text" /> when it is the handler's write failure and the file could not
    /// be opened, writing the pending warning first, or when a write could not be flushed under <c>-N</c> (BL-7533).
    /// </summary>
    /// <param name="text">The info line.</param>
    /// <returns>curl's <c>client returned ERROR on write of N bytes</c>, or <see langword="null" /> to keep the line.</returns>
    private string? ClientWriteErrorFor(string text)
    {
        if (!IsHandlersWriteFailure(text) || FailedWriteLengthOf(state) is not { } length)
        {
            return null;
        }

        WriteWarning(state.OutputFile?.TakeOpenFailureWarning());

        return FailedOutputStdioBuffer.UnflushedWriteMessage(length);
    }

    private static long? FailedWriteLengthOf(RunningTransferState state) =>
        state.OutputFile is { } file ? file.FailedWriteLength : state.StandardOutput.StdioBuffer.UnflushedWriteLength;

    private static bool IsHandlersWriteFailure(string text) =>
        text.StartsWith(HandlersWriteFailure, StringComparison.Ordinal) || text.StartsWith(HandlersHeaderWriteFailure, StringComparison.Ordinal);

    /// <summary>Writes the warning, wrapped as curl wraps it, to <c>warningOutput</c>, when there is both.</summary>
    /// <param name="warning">The warning, or <see langword="null" />.</param>
    private void WriteWarning(string? warning)
    {
        if (warning is null || warningOutput is null)
        {
            return;
        }

        foreach (string line in WarningLineWrapper.WrapLine(warning, terminalColumns))
        {
            warningOutput.Write(Encoding.UTF8.GetBytes(line + Environment.NewLine));
        }

        warningOutput.Flush();
    }

    /// <inheritdoc />
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => inner.ReportResponseHeader(bytes);

    /// <inheritdoc />
    public void ReportConnectionOpened(ConnectionOpenedEvent opened) => inner.ReportConnectionOpened(opened);

    /// <inheritdoc />
    public void ReportConnectionReused(ConnectionReusedEvent reused) => inner.ReportConnectionReused(reused);

    /// <inheritdoc />
    public void ReportTlsHandshake(TlsHandshakeEvent handshake) => inner.ReportTlsHandshake(handshake);

    /// <inheritdoc />
    public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => inner.ReportTlsData(bytes, sent);

    /// <inheritdoc />
    public void ReportTlsMessage(TlsMessageEvent message) => inner.ReportTlsMessage(message);

    /// <inheritdoc />
    public void ReportTlsTrust(TlsTrustEvent trust) => inner.ReportTlsTrust(trust);

    /// <inheritdoc />
    public void ReportWarning(string text) => inner.ReportWarning(text);

    /// <inheritdoc />
    public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) => inner.ReportCertificateVerifyResult(verifyResult, isProxy);

    /// <inheritdoc />
    public void ReportTlsEarlyData(long bytes) => inner.ReportTlsEarlyData(bytes);

    /// <inheritdoc />
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => inner.ReportRequestHeader(bytes);

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes) => inner.ReportDataSent(bytes);

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes) => inner.ReportDataReceived(bytes);
}
