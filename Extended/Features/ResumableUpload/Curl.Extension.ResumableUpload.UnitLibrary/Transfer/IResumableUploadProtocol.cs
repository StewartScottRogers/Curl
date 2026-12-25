namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>
/// What tus 1.0 and the IETF resumable upload draft send at each step of <see cref="ResumableUploadFlow" />: upload
/// creation, append (always <c>PATCH</c>) and offset retrieval (always <c>HEAD</c>).
/// </summary>
internal interface IResumableUploadProtocol
{
    /// <summary>Gets the method that creates the upload.</summary>
    string CreationMethod { get; }

    /// <summary>Gets the header fields of an offset retrieval request.</summary>
    IReadOnlyList<KeyValuePair<string, string>> OffsetRetrievalHeaders { get; }

    /// <summary>Gives the header fields of the request that creates an upload.</summary>
    /// <param name="length">The upload's length in bytes.</param>
    /// <returns>The fields.</returns>
    IReadOnlyList<KeyValuePair<string, string>> CreationHeaders(long length);

    /// <summary>Gives the header fields of a request appending content to the upload.</summary>
    /// <param name="offset">Where the appended content starts.</param>
    /// <param name="completesUpload">Whether the content reaches the upload's last byte.</param>
    /// <returns>The fields.</returns>
    IReadOnlyList<KeyValuePair<string, string>> AppendHeaders(long offset, bool completesUpload);

    /// <summary>Reads the most content a response allows one append.</summary>
    /// <param name="response">The response.</param>
    /// <returns>The limit in bytes, or <see langword="null" /> when the response states none.</returns>
    long? StatedMaxAppendSize(ResumableUploadExchange response);

    /// <summary>
    /// Gives the header fields of the append's empty authentication probe, which curl's handler may send before the content
    /// for <c>--digest</c> or <c>--ntlm</c>: fields a server can accept with no content without completing the upload.
    /// </summary>
    /// <param name="offset">Where the appended content starts.</param>
    /// <returns>The fields.</returns>
    IReadOnlyList<KeyValuePair<string, string>> AppendProbeHeaders(long offset);

    /// <summary>Reads the offset an offset retrieval response gives.</summary>
    /// <param name="response">The response.</param>
    /// <param name="offset">The offset, when there is a valid one.</param>
    /// <returns>Whether the response gave a valid offset.</returns>
    bool TryReadOffset(ResumableUploadExchange response, out long offset);

    /// <summary>Says whether a response states that the upload is not yet complete.</summary>
    /// <param name="response">The response.</param>
    /// <returns><see langword="true" /> only when the response says so.</returns>
    bool SaysUploadIncomplete(ResumableUploadExchange response);
}
