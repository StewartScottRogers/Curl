using Curl.Extended.Protocol.S3.Http;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.S3.Client;

/// <summary>
/// Serves <c>s3://bucket/key</c> (ADR-1090): with <c>-T</c> it uploads to the key, with an empty key or one ending in
/// <c>/</c> it lists the keys under it, otherwise it downloads the object. Where it connects and how it signs come from
/// <see cref="S3Configuration"/> and <see cref="S3Endpoint"/>; the requests are <see cref="S3Operations"/>. What it cannot
/// send it refuses with exit 4 before any connection (<see cref="S3RequestMethod"/>, <see cref="S3ByteRangeRefusal"/>). A key
/// or query that is not valid UTF-8 once percent-decoded ends with exit 3 before any connection (ADR-1429), and so does
/// a URL that names a port: its host is the bucket (ADR-2048).
/// </summary>
/// <param name="connector">Opens each connection.</param>
/// <param name="environment">Gives an environment variable's value, or <see langword="null"/> when it is unset.</param>
/// <param name="partSize">The size of each part of a multipart upload.</param>
internal sealed class S3ProtocolHandler(IConnector connector, Func<string, string?> environment, int partSize) : IUploadLengthCheckingProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.Form | RequestOptions.UploadFile | RequestOptions.Head | RequestOptions.Method | RequestOptions.Header | RequestOptions.TimeCondition | RequestOptions.Append | RequestOptions.Cookie | RequestOptions.Credentials | RequestOptions.BearerToken;

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = ["s3"];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Url.Port >= 0)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, "An s3:// URL takes no port, its host is the bucket: name another server with AWS_ENDPOINT_URL");
        }

        if (KeyOf(context.Url) is not { } key)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, "The S3 object key in the URL is not valid UTF-8");
        }

        if (RefusalOf(context, key) is { } refusal)
        {
            return refusal;
        }

        string bucket = S3Endpoint.BucketOf(context.Url.OriginalString, context.Url.Host);
        S3Configuration configuration = S3Configuration.From(environment, context.Credentials);
        if (S3Endpoint.For(bucket, configuration.Region, configuration.EndpointUrl) is not { } endpoint)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, $"The S3 endpoint \"{configuration.EndpointUrl}\" is not an http or https URL");
        }

        S3HttpHeadReporter headReporter = new(context.Events, context.HeaderOutput);
        WriteCountingStream counted = new(context.Output);
        headReporter.ReportServer(endpoint.Host, endpoint.Port);
        S3Operations operations = new(new S3Client(new SslRequiredConnector(connector, context), context, configuration, endpoint, headReporter), endpoint, bucket, partSize, context.CancellationToken);
        return await WholeResultTransfer.RunWithinMaxFileSizeAsync(context, counted, output => TransferAndReportAsync(operations, context, key, output, counted, headReporter), failure => failure with { Report = headReporter.ReportWith(counted.BytesWritten) });
    }

    private static async ValueTask<TransferResult> TransferAndReportAsync(S3Operations operations, ITransferContext context, string key, Stream output, WriteCountingStream counted, S3HttpHeadReporter headReporter)
    {
        try
        {
            long downloaded = await TransferAsync(operations, context, key, output);
            return TransferResult.Success(downloaded) with { Report = headReporter.ReportWith(context.Upload is null ? downloaded : 0), SourceLastWriteUnixSeconds = headReporter.LastModifiedUnixSeconds };
        }
        catch (S3TransferException failure)
        {
            return TransferResult.Failure(failure.ExitCode, failure.Message, counted.BytesWritten) with { Report = headReporter.ReportWith(counted.BytesWritten) };
        }
        catch (S3HttpException failure)
        {
            return TransferResult.Failure(ExitCodeOf(failure.Failure), failure.Message, counted.BytesWritten) with { Report = headReporter.ReportWith(counted.BytesWritten) };
        }
    }

    private static TransferResult? RefusalOf(ITransferContext context, string key) =>
        (S3RequestMethod.RefusalOf(context) ?? S3ByteRangeRefusal.RefusalOf(context, IsPrefix(key))) is { } unsendable ? TransferResult.Failure(CurlExitCode.NotBuiltIn, unsendable)
        : BearerTokenOptionRefusal.RefusalOf(context) is { } bearer ? TransferResult.Failure(CurlExitCode.FailedInit, bearer)
        : null;

    private static CurlExitCode ExitCodeOf(S3HttpFailure failure) => failure switch
    {
        S3HttpFailure.ReceiveFailed => CurlExitCode.RecvError,
        S3HttpFailure.SendFailed => CurlExitCode.SendError,
        S3HttpFailure.BodyShort => CurlExitCode.PartialFile,
        _ => CurlExitCode.WeirdServerReply,
    };

    private static string? KeyOf(CurlUrl url) =>
        UrlPercentDecoding.Utf8TextOf(url.AbsolutePath) is { } path ? path[Math.Min(1, path.Length)..] : null;

    // A bucket or prefix URL is refused rather than deleting the bucket: -X DELETE removes one object (BL-5647).
    private static Task<long> DeleteObjectAsync(S3Operations operations, ITransferContext context, string key) =>
        IsPrefix(key)
            ? throw new S3TransferException(CurlExitCode.UrlMalformat, "An S3 delete needs an object key in the URL")
            : operations.DeleteAsync(key, S3Endpoint.QueryOf(context.Url.Query));

    private static Task<long> TransferAsync(S3Operations operations, ITransferContext context, string key, Stream output)
    {
        context.Progress.ReportTransferStarted();
        return context.Upload is { } upload
            ? UploadObjectAsync(operations, context, upload, key)
            : context.Http?.CustomMethod == "DELETE" ? DeleteObjectAsync(operations, context, key) : ReadAsync(operations, context, key, output);
    }

    private static Task<long> ReadAsync(S3Operations operations, ITransferContext context, string key, Stream output) =>
        IsPrefix(key)
            ? operations.ListAsync(key, S3Endpoint.QueryOf(context.Url.Query), output, context.Progress)
            : operations.DownloadAsync(key, S3Endpoint.QueryOf(context.Url.Query), output, context.Progress, context.ResumeFrom, context.RangeText);

    private static Task<long> UploadObjectAsync(S3Operations operations, ITransferContext context, Stream upload, string key) =>
        IsPrefix(key)
            ? throw new S3TransferException(CurlExitCode.UrlMalformat, "An S3 upload needs an object key in the URL")
            : operations.UploadAsync(key, S3Endpoint.QueryOf(context.Url.Query), upload, context.Progress);

    private static bool IsPrefix(string key) => key.Length == 0 || key.EndsWith('/');
}
