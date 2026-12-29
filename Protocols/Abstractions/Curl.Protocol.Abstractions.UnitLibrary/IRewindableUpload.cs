namespace Curl.Protocol.Abstractions;

/// <summary>
/// An upload stream that cannot seek but says whether curl's seek callback could still take it
/// back to its start for a resend: curl rewinds only a reader it has read from, and the curl
/// tool's <c>lseek</c> of stdin succeeds when stdin is a file and fails when it is a pipe off
/// Windows (ADR-0524, ADR-1373, BL-2337, BL-5910). A stream that does not implement it is taken
/// as one that can.
/// </summary>
public interface IRewindableUpload
{
    /// <summary>
    /// The exit 65 message when curl could not rewind the upload: the tool's seek callback answered
    /// <c>CURL_SEEKFUNC_CANTSEEK</c>, which is 2.
    /// </summary>
    const string SeekFailedMessage = "seek callback returned error 2";

    /// <summary>
    /// Gets a value indicating whether curl could rewind the upload: when it could not, a followed redirect that keeps
    /// it (STD-619, ADR-1805) and a chunked resend of it to an HTTP/1.0 server fail with exit 65
    /// <see cref="SeekFailedMessage" /> before they connect.
    /// </summary>
    bool CanRewind { get; }

    /// <summary>
    /// Gets a value indicating whether the upload has been read from, so a second send of it starts part way in
    /// unless it is first put back to its start through <see cref="IUploadRewinder" />.
    /// </summary>
    bool HasBeenRead => false;

    /// <summary>
    /// Gets a value indicating whether curl is blocked while it reads the upload, as the tool is for <c>-T -</c>: until the read
    /// ends it neither writes nor looks at its connection, so it meets a dead one only in its next write (ADR-2021).
    /// </summary>
    bool BlocksWhileRead => false;

    /// <summary>
    /// Gets a value indicating whether the upload is being waited for in a read that curl gives up itself when <c>-m</c> passes, as the
    /// tool does off Windows for standard input: its exit 28 then says <c>Timeout was reached</c>, and <c>-v</c>
    /// <c>operation aborted by callback</c> (measured, curl 8.24.0, BL-7549).
    /// </summary>
    bool WaitsInReadThatMaxTimeAborts => false;
}
