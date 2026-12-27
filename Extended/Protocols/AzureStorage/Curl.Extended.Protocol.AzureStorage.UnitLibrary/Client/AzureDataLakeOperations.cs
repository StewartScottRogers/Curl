using System.Globalization;
using Curl.Extended.Protocol.AzureStorage.Bodies;
using Curl.Extended.Protocol.AzureStorage.Http;
using Curl.Extended.Protocol.AzureStorage.Requests;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage.Client;

/// <summary>
/// What an <c>abfs[s]://filesystem@account/path</c> URL does (ADR-1105), each as the Data Lake Storage Gen2 REST API names
/// it: Path Read, Path Create then a Path Update append per block and a Path Update flush, and Path List of one directory,
/// following the <c>x-ms-continuation</c> header to the last page. An upload always creates the file anew, so one whose
/// URL query selects a sub-resource or another copy of the file is refused with exit 4 (ADR-1700).
/// </summary>
/// <param name="client">Sends each request.</param>
/// <param name="blockSize">The most bytes each append sends.</param>
/// <param name="scheme">The URL's scheme, <c>abfs</c> or <c>abfss</c>, for a refusal's message.</param>
internal sealed class AzureDataLakeOperations(AzureStorageClient client, int blockSize, string scheme)
{
    // The query parameters that make a request act on something other than the file's own content.
    private static readonly string[] NotTheFileSelectors = ["comp", "restype", "action", "resource", "snapshot", "versionid"];

    /// <summary>Downloads, uploads or lists what <paramref name="endpoint"/> names.</summary>
    /// <param name="endpoint">The URL's endpoint, whose path is <c>/filesystem/path</c>.</param>
    /// <param name="upload">The bytes to upload, or <see langword="null"/> to download or list.</param>
    /// <param name="output">Where downloaded bytes or listed names go.</param>
    /// <returns>The number of bytes written or uploaded.</returns>
    internal Task<long> TransferAsync(AzureStorageEndpoint endpoint, Stream? upload, Stream output)
    {
        (string fileSystem, string path) = AzureStorageClient.Split(endpoint.Path);
        bool namesDirectory = path.Length == 0 || path.EndsWith('/');
        return upload switch
        {
            null when namesDirectory => ListAsync(endpoint, fileSystem, path.TrimEnd('/'), output),
            null => client.ExchangeAsync("GET", endpoint, [], null, response => client.CopyAsync(response, output)),
            _ when namesDirectory => throw new AzureStorageTransferException(CurlExitCode.UrlMalformat, "An Azure Storage upload needs a file name in the URL"),
            { } bytes => UploadAsync(endpoint, bytes),
        };
    }

    private async Task<long> ListAsync(AzureStorageEndpoint endpoint, string fileSystem, string directory, Stream output)
    {
        long written = 0;
        string? continuation = null;
        HashSet<string> continuationsSent = [];
        string baseQuery = "resource=filesystem&recursive=false" + (directory.Length == 0 ? string.Empty : "&directory=" + Uri.EscapeDataString(directory));
        do
        {
            string query = baseQuery + (continuation is null ? string.Empty : "&continuation=" + Uri.EscapeDataString(continuation));
            (AzureStoragePathList list, string? received) = await client.ExchangeAsync("GET", AzureStorageClient.Operation(endpoint, "/" + Uri.EscapeDataString(fileSystem), query), [], null, ReadPathListAsync);
            written += await client.WriteLinesAsync(list.Paths.Select(path => path.IsDirectory ? path.Name + "/" : path.Name), output);
            client.ReportDownloaded(written);
            continuation = AzureStorageClient.NewTokenOf(received, continuationsSent, "continuation token");
        }
        while (continuation is not null);
        return written;
    }

    private async Task<long> UploadAsync(AzureStorageEndpoint endpoint, Stream upload)
    {
        if (AzureStorageClient.SelectorIn(endpoint.Query, NotTheFileSelectors) is { } selector)
        {
            throw new AzureStorageTransferException(CurlExitCode.NotBuiltIn, $"{scheme}:// does not support ?{selector} on an upload, which creates the file anew");
        }

        // Path Create replaces an existing file, so the first block is read before it: a small source that shrank changes nothing.
        StartLengthUpload source = AzureStorageClient.StartLengthOf(upload);
        byte[] first = await client.ReadBlockAsync(source, blockSize);
        string? etag = await client.ExchangeAsync("PUT", AzureStorageClient.Operation(endpoint, endpoint.Path, "resource=file"), [], [], response => Task.FromResult(response.FindHeader("ETag")));
        long position = 0;
        for (byte[] block = first; block.Length > 0; block = await ReadNextBlockAsync(endpoint, etag, source))
        {
            await client.ExchangeAsync("PATCH", AzureStorageClient.Operation(endpoint, endpoint.Path, "action=append&position=" + Position(position)), [], block, _ => Task.FromResult(0));
            position += block.Length;
            client.ReportUploaded(position);
        }

        return await client.ExchangeAsync("PATCH", AzureStorageClient.Operation(endpoint, endpoint.Path, "action=flush&position=" + Position(position)), [], [], _ => Task.FromResult(position));
    }

    // Path Create has made the file already, empty: a source that cannot be read on takes it away again, unless another writer has changed it since.
    private async Task<byte[]> ReadNextBlockAsync(AzureStorageEndpoint endpoint, string? etag, StartLengthUpload source)
    {
        Exception stopped;
        try
        {
            return await client.ReadBlockAsync(source, blockSize);
        }
        catch (Exception failure) when (etag is not null && failure is AzureStorageTransferException or IOException)
        {
            stopped = failure;
        }

        await DeleteCreatedFileAsync(endpoint, etag!);
        throw stopped;
    }

    // Its own failure is not told: the transfer ends with the reason the upload stopped for.
    private async Task DeleteCreatedFileAsync(AzureStorageEndpoint endpoint, string etag)
    {
        try
        {
            await client.ExchangeAsync("DELETE", endpoint, [new("If-Match", etag)], null, _ => Task.FromResult(0));
        }
        catch (Exception failure) when (failure is AzureStorageTransferException or AzureStorageHttpException)
        {
        }
    }

    private static string Position(long position) => position.ToString(CultureInfo.InvariantCulture);

    private async Task<(AzureStoragePathList List, string? Continuation)> ReadPathListAsync(AzureStorageHttpResponse response)
    {
        string? continuation = response.FindHeader("x-ms-continuation");
        AzureStoragePathList list = AzureStorageClient.ValueOf(AzureStoragePathListParser.Parse(await client.ReadTextAsync(response)));
        return (list, string.IsNullOrEmpty(continuation) ? null : continuation);
    }
}
