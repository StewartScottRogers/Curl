using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap.Fakes;

/// <summary>Records every progress report, in order, as text such as <c>down 3/10</c>.</summary>
public sealed class RecordingTransferProgress : ITransferProgress
{
    public List<string> Reports { get; } = [];

    public void ReportTransferStarted() => Reports.Add("started");

    public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => Reports.Add($"down {bytesSoFar}/{expectedTotal}");

    public void ReportUploaded(long bytesSoFar, long? expectedTotal) => Reports.Add($"up {bytesSoFar}/{expectedTotal}");

    /// <summary>Gets the phase reports, in order: <c>control</c> or <c>data</c>.</summary>
    public List<string> Phases { get; } = [];

    public void ReportControlPhaseBegan() => Phases.Add("control");

    public void ReportDataPhaseBegan() => Phases.Add("data");

    /// <summary>Gets the meter's reset and done reports, in order: <c>reset</c> or <c>done</c>.</summary>
    public List<string> Meter { get; } = [];

    public void ReportCountersReset() => Meter.Add("reset");

    public void ReportTransferDone() => Meter.Add("done");
}
