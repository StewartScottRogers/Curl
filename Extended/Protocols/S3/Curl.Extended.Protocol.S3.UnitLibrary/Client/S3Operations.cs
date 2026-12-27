using System.Globalization;
using System.Text;
using Curl.Extended.Protocol.S3.Http;
using Curl.Extended.Protocol.S3.Xml;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>
/// The three things an <c>s3://</c> URL does (ADR-1090), each as the Amazon S3 API reference names it: GetObject, PutObject
/// or a multipart upload (CreateMultipartUpload, UploadPart, CompleteMultipartUpload) once the upload fills a part, and
/// ListObjectsV2 with the <c>/</c> delimiter, following continuation tokens to the last page.
/// </summary>
/// <param name="client">Sends each request.</param>
/// <param name="endpoint">Names the paths.</param>
/// <param name="bucket">The bucket.</param>
/// <param name="partSize">The size of each part, and the size from which an upload is sent in parts.</param>
/// <param name="cancellationToken">Cancels the transfer.</param>
internal sealed class S3Operations(S3Client client, S3Endpoint endpoint, string bucket, int partSize, CancellationToken cancellationToken)
{
    /// <summary>The most parts a multipart upload takes (API reference, "Amazon S3 multipart upload limits").</summary>
    internal const int MaxPartCount = 10_000;

    /// <summary>The largest object S3 stores, 5 TiB ("Amazon S3 multipart upload limits").</summary>
    internal const long MaxObjectLength = 5L * 1024 * 1024 * 1024 * 1024;

    /// <summary>
    /// Gives the part size an upload of <paramref name="length"/> bytes is sent in: <paramref name="partSize"/>, or the
    /// smallest size that keeps it within <see cref="MaxPartCount"/> parts (ADR-1775).
    /// </summary>
    /// <param name="length">The bytes left to upload.</param>
    /// <param name="partSize">The part size an upload starts from.</param>
    /// <returns>The part size.</returns>
    /// <exception cref="S3TransferException">Exit 25 when the upload is longer than the largest object S3 stores.</exception>
    internal static int PartSizeFor(long length, int partSize) =>
        length <= MaxObjectLength
            ? (int)Math.Max(partSize, (length + MaxPartCount - 1) / MaxPartCount)
            : throw new S3TransferException(CurlExitCode.UploadFailed, string.Create(CultureInfo.InvariantCulture, $"An S3 object holds at most 5 TiB, and this upload is {length} bytes"));

    /// <summary>Writes the object at <paramref name="key"/> to <paramref name="output"/> (GetObject).</summary>
    /// <param name="key">The object key.</param>
    /// <param name="query">The URL's own query parameters, sent as they are (for example <c>versionId</c>).</param>
    /// <param name="output">Where the object's bytes go.</param>
    /// <param name="progress">Told the bytes written so far after each read, so a timeout counts them.</param>
    /// <returns>The number of bytes written.</returns>
    /// <param name="resumeFrom">The <c>-C</c> offset: above zero sends <c>Range: bytes=N-</c> and appends what follows; as curl does over https, a 416 means nothing is left, and a 200 that is not exactly the bytes already held fails with exit 33.</param>
    /// <param name="rangeText">The <c>-r</c> text as typed, sent as <c>Range: bytes=</c> and the text; whatever status S3 answers is delivered as over https.</param>
    internal Task<long> DownloadAsync(string key, IReadOnlyList<KeyValuePair<string, string>> query, Stream output, ITransferProgress progress, long? resumeFrom = null, string? rangeText = null)
    {
        bool resuming = resumeFrom is > 0;
        string? range = resuming ? string.Create(CultureInfo.InvariantCulture, $"bytes={resumeFrom}-") : rangeText is null ? null : "bytes=" + rangeText;
        return client.ExchangeAsync("GET", endpoint.PathOf(bucket, key), query, null, response => ReadObjectAsync(response, output, progress, resuming ? resumeFrom : null, range is null), range);
    }

    private async Task<long> ReadObjectAsync(S3HttpResponse response, Stream output, ITransferProgress progress, long? resumeFrom, bool wholeObject)
    {
        if (response.StatusCode == S3Client.RangeNotSatisfiable)
        {
            return resumeFrom is null
                ? throw S3Client.ErrorOf(response.StatusCode, await client.ReadTextAsync(response))
                : 0;
        }

        return resumeFrom is { } offset && response.StatusCode != 206
            ? NothingLeftOf(response, offset)
            : await CopyAsync(response, output, progress, wholeObject);
    }

    // A resume answered with the whole object: only one exactly the size already held has nothing to add, as over https.
    private static long NothingLeftOf(S3HttpResponse response, long offset) =>
        long.TryParse(response.FindHeader("Content-Length"), CultureInfo.InvariantCulture, out long length) && length == offset
            ? 0
            : throw new S3TransferException(CurlExitCode.RangeError, "HTTP server does not seem to support byte ranges. Cannot resume.");

    /// <summary>Deletes the object at <paramref name="key"/> (DeleteObject); a 204 is success, any other 3xx or above fails as the other operations do.</summary>
    /// <param name="key">The object key.</param>
    /// <param name="query">The URL's own query parameters, sent as they are (for example <c>versionId</c>).</param>
    /// <returns>Zero: a delete transfers no bytes.</returns>
    /// <exception cref="S3TransferException">Exit 4, before any request, when S3 defines no such query for a delete (ADR-1819).</exception>
    internal Task<long> DeleteAsync(string key, IReadOnlyList<KeyValuePair<string, string>> query)
    {
        S3WriteQueryRefusal.RefuseUnknownDeleteQuery(query);
        return client.ExchangeAsync("DELETE", endpoint.PathOf(bucket, key), query, null, _ => Task.FromResult(0L));
    }

    /// <summary>Writes, one per line, the common prefixes and then the keys of each page of the listing under <paramref name="prefix"/> (ListObjectsV2).</summary>
    /// <param name="prefix">The prefix the keys start with, empty for the whole bucket.</param>
    /// <param name="query">The URL's own query parameters; each replaces curl's default of the same name (<c>delimiter</c>), except <c>prefix</c>, which is appended to <paramref name="prefix"/>, and <c>list-type</c> and <c>continuation-token</c>, which curl owns (ADR-1315).</param>
    /// <param name="output">Where the lines go.</param>
    /// <param name="progress">Told the bytes written after each page, so a timeout counts them.</param>
    /// <returns>The number of bytes written.</returns>
    /// <exception cref="S3TransferException">Exit 8 when a page repeats a continuation token already sent, since the listing could then never end.</exception>
    internal async Task<long> ListAsync(string prefix, IReadOnlyList<KeyValuePair<string, string>> query, Stream output, ITransferProgress progress)
    {
        long written = 0;
        string? continuationToken = null;
        HashSet<string> tokensSent = [];
        do
        {
            S3ObjectListing listing = await client.ExchangeAsync("GET", endpoint.PathOf(bucket, string.Empty), ListQuery(prefix, query, continuationToken), null, ReadListingAsync);
            byte[] lines = Encoding.UTF8.GetBytes(string.Concat(listing.CommonPrefixes.Concat(listing.Objects.Select(listed => listed.Key)).Select(name => ServerTextEscaping.EscapeListedName(name) + "\n")));
            await output.WriteAsync(lines, cancellationToken);
            written += lines.Length;
            progress.ReportDownloaded(written, null);
            continuationToken = NewTokenOf(listing.IsTruncated ? listing.NextContinuationToken : null, tokensSent);
        }
        while (continuationToken is not null);
        return written;
    }

    /// <summary>
    /// Uploads <paramref name="upload"/> to <paramref name="key"/>: in one PutObject when it is shorter than a part, otherwise in
    /// parts of <c>partSize</c> bytes, or as many more as keep a known length within the part count (<see cref="PartSizeFor"/>),
    /// the last one shorter. A source that shrinks stops it before the object is made (<see cref="StartLengthUpload"/>), and parts already sent are aborted. An upload of unknown length that outgrows the part count stops before the part past it (ADR-1775). A URL query names what the PutObject writes (for example
    /// <c>?tagging</c>, PutObjectTagging), so it goes on that request, and an upload that would need parts is refused (ADR-1687).
    /// </summary>
    /// <param name="key">The object key.</param>
    /// <param name="upload">The bytes to upload.</param>
    /// <param name="query">The URL's own query parameters, sent and signed with the PutObject, which then carries <c>Content-MD5</c> too.</param>
    /// <param name="progress">Told the bytes sent so far after each request, so a timeout counts them.</param>
    /// <returns>The number of bytes uploaded.</returns>
    /// <exception cref="S3TransferException">Exit 4, before any request, when S3 defines no such query for an upload (ADR-1819), or there is a query and the upload fills a part; exit 25 when it is too long for S3; exit 26 when the source shrank.</exception>
    internal async Task<long> UploadAsync(string key, IReadOnlyList<KeyValuePair<string, string>> query, Stream upload, ITransferProgress progress)
    {
        S3WriteQueryRefusal.RefuseUnknownUploadQuery(query);
        string path = endpoint.PathOf(bucket, key);
        StartLengthUpload source = new(upload, (exitCode, message) => new S3TransferException(exitCode, message));
        int size = source.Length is { } length ? PartSizeFor(length, partSize) : partSize;
        byte[] first = await source.ReadPieceAsync(size, cancellationToken);
        if (first.Length < partSize)
        {
            long sentWhole = await client.ExchangeAsync("PUT", path, query, first, _ => Task.FromResult((long)first.Length), sendContentMd5: query.Count > 0);
            progress.ReportUploaded(sentWhole, null);
            return sentWhole;
        }

        if (query.Count > 0)
        {
            throw new S3TransferException(CurlExitCode.NotBuiltIn, string.Create(CultureInfo.InvariantCulture, $"s3:// does not support a ?query on an upload of {partSize} bytes or more, which would be a multipart upload"));
        }

        return await UploadInPartsAsync(path, source, first, size, progress);
    }

    private async Task<long> UploadInPartsAsync(string path, StartLengthUpload upload, byte[] first, int size, ITransferProgress progress)
    {
        S3MultipartUpload started = await client.ExchangeAsync("POST", path, [new("uploads", string.Empty)], [], ReadInitiatedAsync);
        List<S3UploadedPart> parts = [];
        long sent = 0;
        for (byte[] part = first; part.Length > 0; part = await ReadNextPartAsync(path, started.UploadId, upload, parts.Count, size))
        {
            int number = parts.Count + 1;
            KeyValuePair<string, string>[] partQuery = [new("partNumber", number.ToString(CultureInfo.InvariantCulture)), new("uploadId", started.UploadId)];
            parts.Add(new S3UploadedPart(number, await client.ExchangeAsync("PUT", path, partQuery, part, ETagOf)));
            sent += part.Length;
            progress.ReportUploaded(sent, null);
        }

        byte[] completion = Encoding.UTF8.GetBytes(S3CompleteMultipartUploadWriter.Write(parts));
        return await client.ExchangeAsync("POST", path, [new("uploadId", started.UploadId)], completion, response => ReadCompletedAsync(response, sent));
    }

    // An upload that cannot go on is aborted, so S3 does not keep, and charge for, the parts of an object that never comes to be.
    private async Task<byte[]> ReadNextPartAsync(string path, string uploadId, StartLengthUpload upload, int sentParts, int size)
    {
        Exception stopped;
        try
        {
            byte[] part = await upload.ReadPieceAsync(size, cancellationToken);
            return part.Length > 0 && sentParts == MaxPartCount
                ? throw new S3TransferException(CurlExitCode.UploadFailed, string.Create(CultureInfo.InvariantCulture, $"An S3 upload of unknown length needs more than {MaxPartCount} parts of {size} bytes; upload a file, whose length is known"))
                : part;
        }
        catch (Exception failure) when (failure is S3TransferException or IOException)
        {
            stopped = failure;
        }

        await AbortAsync(path, uploadId);
        throw stopped;
    }

    // AbortMultipartUpload. Its own failure is not told: the transfer ends with the reason it was aborted for.
    private async Task AbortAsync(string path, string uploadId)
    {
        try
        {
            await client.ExchangeAsync("DELETE", path, [new("uploadId", uploadId)], null, _ => Task.FromResult(0L));
        }
        catch (Exception failure) when (failure is S3TransferException or S3HttpException)
        {
        }
    }

    private static string? NewTokenOf(string? token, HashSet<string> tokensSent) =>
        token is not null && !tokensSent.Add(token)
            ? throw new S3TransferException(CurlExitCode.WeirdServerReply, $"S3 server repeated the continuation token \"{token}\", so the listing cannot end")
            : token;

    private static List<KeyValuePair<string, string>> ListQuery(string prefix, IReadOnlyList<KeyValuePair<string, string>> urlQuery, string? continuationToken)
    {
        string[] owned = ["list-type", "continuation-token", "prefix", "delimiter"];
        List<KeyValuePair<string, string>> query = [new("list-type", "2")];
        query.Add(urlQuery.FirstOrDefault(parameter => parameter.Key == "delimiter") is { Key: not null } delimiter ? delimiter : new("delimiter", "/"));
        query.Add(new("prefix", prefix + urlQuery.FirstOrDefault(parameter => parameter.Key == "prefix").Value));
        query.AddRange(urlQuery.Where(parameter => !owned.Contains(parameter.Key)));
        if (continuationToken is not null)
        {
            query.Add(new("continuation-token", continuationToken));
        }

        return query;
    }

    private static Task<string> ETagOf(S3HttpResponse response) =>
        Task.FromResult(response.FindHeader("ETag") ?? throw new S3TransferException(CurlExitCode.WeirdServerReply, "S3 sent no ETag for an uploaded part"));

    private static T ValueOf<T>(S3XmlParseResult<T> result)
        where T : class =>
        result.Value ?? throw new S3TransferException(CurlExitCode.WeirdServerReply, $"S3 sent a body curl cannot read: {result.Failure}");

    // A whole object is held until it matches every hash S3 declared for it, so tampered bytes never reach the output (ADR-1566).
    private async Task<long> CopyAsync(S3HttpResponse response, Stream output, ITransferProgress progress, bool wholeObject)
    {
        List<DeclaredContentDigest> declared = wholeObject ? StorageDownloadVerification.DeclaredBy(response.FindHeader, EtagIsMd5(response)) : [];
        WholeResultTransfer.RefuseDeclaredLength(output, response.FindHeader("Content-Length"));
        (long copied, string? contradicted) = await StorageDownloadVerification.CopyAsync(response.Body, output, declared, downloaded => progress.ReportDownloaded(downloaded, null), cancellationToken);
        return contradicted is null ? copied : throw new S3TransferException(CurlExitCode.WeirdServerReply, $"The downloaded content does not match the hash S3 declared in {contradicted}.");
    }

    // The ETag of an object stored under a KMS key is not its MD5; any other 32-digit ETag is.
    private static bool EtagIsMd5(S3HttpResponse response) => !(response.FindHeader("x-amz-server-side-encryption") ?? string.Empty).StartsWith("aws:kms", StringComparison.OrdinalIgnoreCase);

    private async Task<S3ObjectListing> ReadListingAsync(S3HttpResponse response) =>
        ValueOf(S3ListBucketResultParser.Parse(await client.ReadTextAsync(response)));

    private async Task<S3MultipartUpload> ReadInitiatedAsync(S3HttpResponse response) =>
        ValueOf(S3InitiateMultipartUploadResultParser.Parse(await client.ReadTextAsync(response)));

    // CompleteMultipartUpload can answer 200 OK with an Error body (API reference, CompleteMultipartUpload, "Description"); only its
    // result means the object exists. S3 may send white space first, to keep the connection open.
    private async Task<long> ReadCompletedAsync(S3HttpResponse response, long sent)
    {
        string body = (await client.ReadTextAsync(response)).TrimStart();
        if (S3ErrorResponseParser.Parse(body).Succeeded)
        {
            throw S3Client.ErrorOf(response.StatusCode, body);
        }

        _ = ValueOf(S3CompleteMultipartUploadResult.Parse(body));
        return sent;
    }
}
