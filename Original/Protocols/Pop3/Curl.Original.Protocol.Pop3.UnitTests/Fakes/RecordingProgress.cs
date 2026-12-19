using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3.Fakes;

/// <summary>
/// An <see cref="ITransferProgress" /> that records what it was told.
/// </summary>
public sealed class RecordingProgress : ITransferProgress
{
    /// <summary>Gets a value indicating whether the transfer was reported started.</summary>
    public bool Started { get; private set; }

    /// <summary>Gets every download report, in order.</summary>
    public List<(long BytesSoFar, long? ExpectedTotal)> Downloaded { get; } = [];

    /// <inheritdoc />
    public void ReportTransferStarted() => Started = true;

    /// <inheritdoc />
    public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => Downloaded.Add((bytesSoFar, expectedTotal));

    /// <inheritdoc />
    public void ReportUploaded(long bytesSoFar, long? expectedTotal)
    {
    }

    /// <summary>Gets the phase reports, in order: <c>control</c> or <c>data</c>.</summary>
    public List<string> Phases { get; } = [];

    /// <inheritdoc />
    public void ReportControlPhaseBegan() => Phases.Add("control");

    /// <inheritdoc />
    public void ReportDataPhaseBegan() => Phases.Add("data");
}
