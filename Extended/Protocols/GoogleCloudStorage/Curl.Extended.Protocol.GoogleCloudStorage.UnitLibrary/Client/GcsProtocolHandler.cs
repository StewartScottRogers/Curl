using Curl.Extended.Protocol.GoogleCloudStorage.Http;
using Curl.Extended.Protocol.GoogleCloudStorage.Signing;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.GoogleCloudStorage.Client;

/// <summary>
/// Serves <c>gs://bucket/object</c> (ADR-1099): with <c>-T</c> it uploads the object, with an empty name or one ending in
/// <c>/</c> it lists the names under it, otherwise it downloads the object, sending <c>-r</c> and <c>-C</c> as a
/// <c>Range</c> header; an upload or a listing refuses both (ADR-1359). <c>--oauth2-bearer</c> sends an OAuth 2.0
/// access token; otherwise <c>--user ACCESS_ID:SECRET</c> signs with an HMAC key; with neither the requests go
/// unauthenticated, for public objects. A region other than <c>auto</c> is named in curl's own
/// <c>--aws-sigv4 provider1:provider2:region:service</c> form (ADR-1191). The server is <see cref="GcsEndpoint"/>; the requests are <see cref="GcsOperations"/>.
/// An object name or query that is not valid UTF-8 once percent-decoded ends with exit 3 before any connection (ADR-1429).
/// So does a URL that names a port: its host is the bucket (ADR-2048).
/// </summary>
/// <param name="connector">Opens each connection.</param>
/// <param name="environment">Gives an environment variable's value, or <see langword="null"/> when it is unset.</param>
internal sealed class GcsProtocolHandler(IConnector connector, Func<string, string?> environment) : IUploadLengthCheckingProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.Form | RequestOptions.UploadFile | RequestOptions.Head | RequestOptions.Method | RequestOptions.Header | RequestOptions.TimeCondition | RequestOptions.Append | RequestOptions.Cookie | RequestOptions.Credentials | RequestOptions.BearerToken;

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = ["gs"];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Url.Port >= 0)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, "A gs:// URL takes no port, its host is the bucket: name another server with STORAGE_EMULATOR_HOST");
        }

        if (ObjectNameOf(context.Url) is not { } objectName)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, "The Cloud Storage object name in the URL is not valid UTF-8");
        }

        if (RefusalOf(context, objectName) is { } refusal)
        {
            return TransferResult.Failure(CurlExitCode.NotBuiltIn, refusal);
        }

        string? emulatorHost = environment("STORAGE_EMULATOR_HOST");
        if (GcsEndpoint.For(emulatorHost) is not { } endpoint)
        {
            return TransferResult.Failure(CurlExitCode.UrlMalformat, $"The Cloud Storage endpoint \"{emulatorHost}\" is not an http or https URL");
        }

        GcsHmacKey? hmacKey = context.Credentials is { } user ? new GcsHmacKey(user.UserName, user.Password, RegionOf(context)) : null;
        GcsHttpHeadReporter headReporter = new(context.Events, context.HeaderOutput);
        WriteCountingStream counted = new(context.Output);
        headReporter.ReportServer(endpoint.Host, endpoint.Port);
        GcsOperations operations = new(new GcsClient(new SslRequiredConnector(connector, context), context, endpoint, BearerTokenOf(context), hmacKey, headReporter), GcsEndpoint.BucketOf(context.Url.OriginalString, context.Url.Host), context.CancellationToken);
        return await WholeResultTransfer.RunWithinMaxFileSizeAsync(context, counted, output => TransferAndReportAsync(operations, context, objectName, output, counted, headReporter), failure => failure with { Report = headReporter.ReportWith(counted.BytesWritten) });
    }

    private static async ValueTask<TransferResult> TransferAndReportAsync(GcsOperations operations, ITransferContext context, string objectName, Stream output, WriteCountingStream counted, GcsHttpHeadReporter headReporter)
    {
        try
        {
            long downloaded = await TransferAsync(operations, context, objectName, output);
            return TransferResult.Success(downloaded) with { Report = headReporter.ReportWith(context.Upload is null ? downloaded : 0), SourceLastWriteUnixSeconds = headReporter.LastModifiedUnixSeconds };
        }
        catch (GcsTransferException failure)
        {
            return TransferResult.Failure(failure.ExitCode, failure.Message, counted.BytesWritten) with { Report = headReporter.ReportWith(counted.BytesWritten) };
        }
        catch (GcsHttpException failure)
        {
            return TransferResult.Failure(ExitCodeOf(failure.Failure), failure.Message, counted.BytesWritten) with { Report = headReporter.ReportWith(counted.BytesWritten) };
        }
    }

    private static CurlExitCode ExitCodeOf(GcsHttpFailure failure) =>
        failure switch
        {
            GcsHttpFailure.ReceiveFailed => CurlExitCode.RecvError,
            GcsHttpFailure.SendFailed => CurlExitCode.SendError,
            GcsHttpFailure.BodyShort => CurlExitCode.PartialFile,
            _ => CurlExitCode.WeirdServerReply,
        };

    /// <summary>The third field of <c>--aws-sigv4</c> (<c>goog4:goog:us-east1:storage</c> gives <c>us-east1</c>), or <c>auto</c> when it names none.</summary>
    private static string RegionOf(ITransferContext context)
    {
        string[] fields = (context.Http?.AwsSigV4 ?? string.Empty).Split(':');
        return fields.Length > 2 && fields[2].Length > 0 ? fields[2] : GcsHmacKey.AutoRegion;
    }

    private static string? BearerTokenOf(ITransferContext context) =>
        context.Http?.BearerToken is { } token && !string.IsNullOrWhiteSpace(token) ? token : null;

    private static string? ObjectNameOf(CurlUrl url) =>
        UrlPercentDecoding.Utf8TextOf(url.AbsolutePath) is { } path ? path[Math.Min(1, path.Length)..] : null;

    // An unsendable method is refused first; then -r and -C, which only an object download honours.
    private static string? RefusalOf(ITransferContext context, string objectName) =>
        GcsRequestMethod.RefusalOf(context)
        ?? (context.Upload is null && !NamesPrefix(objectName) ? null : GcsByteRangeRefusal.RefusalOf(context));

    private static bool NamesPrefix(string objectName) => objectName.Length == 0 || objectName.EndsWith('/');

    private static Task<long> TransferAsync(GcsOperations operations, ITransferContext context, string objectName, Stream output)
    {
        bool namesPrefix = NamesPrefix(objectName);
        context.Progress.ReportTransferStarted();
        return context.Upload switch
        {
            null when namesPrefix => operations.ListAsync(objectName, GcsEndpoint.QueryOf(context.Url.Query), output, context.Progress),
            null => operations.DownloadAsync(objectName, GcsEndpoint.QueryOf(context.Url.Query), output, context.Progress, context.ResumeFrom, context.RangeText),
            _ when namesPrefix => throw new GcsTransferException(CurlExitCode.UrlMalformat, "A Cloud Storage upload needs an object name in the URL"),
            { } upload => operations.UploadAsync(objectName, GcsEndpoint.QueryOf(context.Url.Query), upload, context.Progress),
        };
    }
}
