using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// One transfer's share of a <c>-Z</c> run's <see cref="ParallelProgressMeter" />: the bytes and sizes
/// its handler reports, as curl's <c>xferinfo_cb</c> keeps them on its <c>per_transfer</c>, and whether
/// it is live. Each report asks the meter to draw, as activity wakes curl's loop.
/// </summary>
/// <param name="meter">The run's meter.</param>
/// <param name="figuresLock">The meter's lock, taken for every change.</param>
internal sealed class ParallelTransferProgress(ParallelProgressMeter meter, object figuresLock) : ITransferProgress
{
    /// <summary>The bytes the current attempt reported received, apart from <see cref="RetainedDownloaded" />.</summary>
    private long attemptDownloaded;

    /// <summary>Gets the bytes received so far: those kept from earlier attempts and the current attempt's, as curl's <c>dlnow</c> plus <c>dlretry</c>.</summary>
    internal long Downloaded => attemptDownloaded + RetainedDownloaded;

    /// <summary>Gets the bytes earlier attempts received and the output file kept for a resumed one, as curl's <c>dlretry</c>.</summary>
    internal long RetainedDownloaded { get; private set; }

    /// <summary>Gets the expected download size; zero while unknown, as curl's <c>dltotal</c>.</summary>
    internal long DownloadTotal { get; private set; }

    /// <summary>Gets the bytes sent so far.</summary>
    internal long Uploaded { get; private set; }

    /// <summary>Gets the expected upload size; zero while unknown, as curl's <c>ultotal</c>.</summary>
    internal long UploadTotal { get; private set; }

    /// <summary>Gets or sets a value indicating whether the meter's run total holds <see cref="DownloadTotal" />.</summary>
    internal bool DownloadTotalAdded { get; set; }

    /// <summary>Gets or sets a value indicating whether the meter's run total holds <see cref="UploadTotal" />.</summary>
    internal bool UploadTotalAdded { get; set; }

    /// <summary>Gets a value indicating whether the transfer is running, as curl's <c>added</c>.</summary>
    internal bool IsLive { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the transfer is binding its <c>--interface</c> and not yet past
    /// connect, which blocks curl's loop, so the meter draws nothing until it ends or reports itself
    /// started (AF-0237, ADR-0661).
    /// </summary>
    internal bool HoldsTheLoop { get; private set; }

    /// <summary>
    /// Marks the transfer running, once it may connect. Nothing is drawn: curl draws once it has added
    /// every transfer it can, which the runner says (<c>ParallelRun.WaitForFreeSlotAsync</c>).
    /// </summary>
    /// <param name="bindsInterface">
    /// Whether <c>--interface</c> was given, so the transfer holds the meter's draws until it is past
    /// connect (<see cref="HoldsTheLoop" />).
    /// </param>
    internal void MarkLive(bool bindsInterface = false)
    {
        lock (figuresLock)
        {
            IsLive = true;
            HoldsTheLoop = bindsInterface;
        }
    }

    /// <summary>
    /// Draws a line when due, as curl's first <c>curl_multi_perform</c> does once it has started the
    /// connect and written <c>Trying</c> (AF-0824), before the connection is established.
    /// </summary>
    internal void ReportConnectAttemptStarted() => meter.DrawIfDue();

    /// <summary>
    /// Readies the transfer for a retried attempt, as curl's <c>progress_reset_retry</c> does: the bytes
    /// the output file keeps for the attempt to resume after count on (curl's <c>dlretry</c>), and the
    /// figures the attempt reports start again, so the meter counts the whole file once.
    /// </summary>
    /// <param name="bytesKept">The bytes the retried attempt wrote that the output file keeps; zero when none.</param>
    internal void ResetForRetry(long bytesKept)
    {
        lock (figuresLock)
        {
            RetainedDownloaded += bytesKept;
            attemptDownloaded = 0;
            Uploaded = 0;
            DownloadTotal = 0;
            UploadTotal = 0;
        }
    }

    /// <summary>Ends the transfer on the meter (<see cref="ParallelProgressMeter.EndTransfer" />).</summary>
    internal void End() => meter.EndTransfer(this);

    /// <inheritdoc />
    /// <remarks>
    /// A transfer that held the meter's draws while it bound <c>--interface</c> lets them go, and a line
    /// is drawn when due, as curl's loop draws once its blocking connect step returns.
    /// </remarks>
    public void ReportTransferStarted()
    {
        bool released;
        lock (figuresLock)
        {
            released = HoldsTheLoop;
            HoldsTheLoop = false;
        }

        if (released)
        {
            meter.DrawIfDue();
        }
    }

    /// <inheritdoc />
    /// <remarks>A size the handler knows counts the bytes kept from earlier attempts too, as curls <c>xferinfo_cb</c> adds <c>dlretry</c> to <c>dltotal</c>.</remarks>
    public void ReportDownloaded(long bytesSoFar, long? expectedTotal)
    {
        lock (figuresLock)
        {
            attemptDownloaded = bytesSoFar;
            DownloadTotal = expectedTotal is > 0 ? expectedTotal.Value + RetainedDownloaded : 0;
        }

        meter.DrawIfDue();
    }

    /// <inheritdoc />
    public void ReportUploaded(long bytesSoFar, long? expectedTotal)
    {
        lock (figuresLock)
        {
            Uploaded = bytesSoFar;
            UploadTotal = expectedTotal ?? 0;
        }

        meter.DrawIfDue();
    }

    /// <inheritdoc />
    public void ReportTransferDone()
    {
        // Nothing to record: the runner ends the transfer on the meter through End, once its reports are
        // written, as curl's tool ends a parallel transfer only when its message arrives.
    }
}
