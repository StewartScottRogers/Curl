using System.Buffers;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Checks that the bytes of a storage download are the bytes the service declared (ADR-1566): the hashes a response
/// names in <c>Content-MD5</c>, <c>x-ms-blob-content-md5</c>, <c>x-goog-hash</c>, <c>x-amz-checksum-*</c> and, where it is an
/// MD5, <c>ETag</c>, which are how gsutil, azcopy and the AWS SDKs notice corruption.
/// </summary>
public static class StorageDownloadVerification
{
    private const int BlockSize = 81920;

    /// <summary>Starts a check for every whole-object hash the response declares.</summary>
    /// <param name="findHeader">Gives a response header's value, or <see langword="null"/> when it has none.</param>
    /// <param name="etagIsMd5">Whether the service says an unquoted 32-digit <c>ETag</c> is the object's MD5 (S3 does, but not for an object stored with a KMS key).</param>
    /// <returns>One check per declared hash; empty when the response declares none.</returns>
    public static List<DeclaredContentDigest> DeclaredBy(Func<string, string?> findHeader, bool etagIsMd5)
    {
        List<DeclaredContentDigest> declared = [];
        AddBase64(declared, "Content-MD5", "md5", findHeader("Content-MD5"));
        AddBase64(declared, "x-ms-blob-content-md5", "md5", findHeader("x-ms-blob-content-md5"));
        foreach (string algorithm in (string[])["sha256", "sha1", "crc32c", "crc32"])
        {
            AddBase64(declared, "x-amz-checksum-" + algorithm, algorithm, findHeader("x-amz-checksum-" + algorithm));
        }

        foreach (string pair in (findHeader("x-goog-hash") ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            int equals = pair.IndexOf('=', StringComparison.Ordinal);
            if (equals > 0)
            {
                AddBase64(declared, "x-goog-hash " + pair[..equals], pair[..equals], pair[(equals + 1)..]);
            }
        }

        AddEtag(declared, etagIsMd5 ? findHeader("ETag") : null);
        return declared;
    }

    /// <summary>
    /// Copies <paramref name="source"/> to <paramref name="output"/> once it is known to match every hash in
    /// <paramref name="declared"/>: the bytes are held in a temporary file as they arrive, so a body that contradicts a hash
    /// writes nothing to the output. With nothing declared the bytes pass straight through.
    /// </summary>
    /// <param name="source">The body.</param>
    /// <param name="output">Where the body goes.</param>
    /// <param name="declared">The hashes the service declared; disposed here.</param>
    /// <param name="reportDownloaded">Told the bytes received so far after each read.</param>
    /// <param name="cancellationToken">Cancels the copy.</param>
    /// <param name="spoolDirectory">The folder that holds the temporary file; the system temporary folder when <see langword="null"/>.</param>
    /// <returns>The bytes written to <paramref name="output"/>, and the source of the first hash the body contradicts, or <see langword="null"/> when none.</returns>
    public static async Task<(long Copied, string? Contradicted)> CopyAsync(Stream source, Stream output, List<DeclaredContentDigest> declared, Action<long> reportDownloaded, CancellationToken cancellationToken, string? spoolDirectory = null)
    {
        try
        {
            if (declared.Count == 0)
            {
                return (await CopyThroughAsync(source, output, null, reportDownloaded, cancellationToken), null);
            }

            return await CopyOnceVerifiedAsync(source, output, declared, reportDownloaded, cancellationToken, spoolDirectory);
        }
        finally
        {
            declared.ForEach(digest => digest.Dispose());
        }
    }

    private static async Task<(long Copied, string? Contradicted)> CopyOnceVerifiedAsync(Stream source, Stream output, List<DeclaredContentDigest> declared, Action<long> reportDownloaded, CancellationToken cancellationToken, string? spoolDirectory)
    {
        await using FileStream spool = OpenSpoolFile(spoolDirectory);
        long received = await CopyThroughAsync(source, spool, declared, reportDownloaded, cancellationToken);
        string? contradicted = FirstContradictedSource(declared);
        if (contradicted is not null)
        {
            return (0, contradicted);
        }

        spool.Position = 0;
        await spool.CopyToAsync(output, BlockSize, cancellationToken);
        return (received, null);
    }

    private static FileStream OpenSpoolFile(string? spoolDirectory) =>
        new(Path.Combine(spoolDirectory ?? Path.GetTempPath(), "curl-download-" + Guid.NewGuid().ToString("N") + ".tmp"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, BlockSize, FileOptions.DeleteOnClose | FileOptions.Asynchronous);

    private static string? FirstContradictedSource(List<DeclaredContentDigest> declared) =>
        declared.FirstOrDefault(digest => !digest.Matches())?.Source;

    private static async Task<long> CopyThroughAsync(Stream source, Stream destination, List<DeclaredContentDigest>? declared, Action<long> reportDownloaded, CancellationToken cancellationToken)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(BlockSize);
        try
        {
            long copied = 0;
            int read;
            while ((read = await source.ReadAsync(buffer.AsMemory(0, BlockSize), cancellationToken)) > 0)
            {
                declared?.ForEach(digest => digest.Append(buffer.AsSpan(0, read)));
                await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                copied += read;
                reportDownloaded(copied);
            }

            return copied;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    // A composite checksum of a multipart object reads "base64-partcount" and covers the parts, not the object: it never decodes here.
    private static void AddBase64(List<DeclaredContentDigest> declared, string source, string algorithm, string? value)
    {
        byte[] bytes = new byte[64];
        if (value is not null && Convert.TryFromBase64String(value, bytes, out int length) && DeclaredContentDigest.Start(source, algorithm, bytes[..length]) is { } digest)
        {
            declared.Add(digest);
        }
    }

    private static void AddEtag(List<DeclaredContentDigest> declared, string? etag)
    {
        string text = etag?.Trim('"') ?? string.Empty;
        if (text.Length == 32 && text.All(Uri.IsHexDigit))
        {
            declared.Add(DeclaredContentDigest.Start("ETag", "md5", Convert.FromHexString(text))!);
        }
    }
}
