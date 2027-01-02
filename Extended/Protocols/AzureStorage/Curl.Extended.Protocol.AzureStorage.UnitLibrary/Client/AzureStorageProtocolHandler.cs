using Curl.Extended.Protocol.AzureStorage.Http;
using Curl.Extended.Protocol.AzureStorage.Requests;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage.Client;

/// <summary>
/// Serves <c>az://account/container/blob</c> through <see cref="AzureBlobOperations"/> and
/// <c>abfs[s]://filesystem@account/path</c> through <see cref="AzureDataLakeOperations"/> (ADR-1105): with <c>-T</c> it
/// uploads, with an empty name or one ending in <c>/</c> it lists, otherwise it downloads. The URL is mapped by
/// <see cref="AzureStorageUrlMapping"/> and authorized with the credential <see cref="AzureStorageCredential.Choose"/> picks.
/// A path or query that is not valid UTF-8 once percent-decoded ends with exit 3 before any connection (ADR-1429).
/// </summary>
/// <param name="connector">Opens each connection.</param>
/// <param name="environment">Gives an environment variable's value, or <see langword="null"/> when it is unset.</param>
/// <param name="blockSize">The size of each uploaded block, and the size from which an upload is sent in blocks.</param>
/// <param name="maxBlockCount">The most blocks an <c>az://</c> upload commits a blob from (ADR-1213).</param>
internal sealed class AzureStorageProtocolHandler(IConnector connector, Func<string, string?> environment, int blockSize, int maxBlockCount) : IUploadLengthCheckingProtocolHandler, IDeclaresRequestOptions
{
    /// <inheritdoc />
    public RequestOptions UnderstoodRequestOptions => RequestOptions.Data | RequestOptions.Form | RequestOptions.UploadFile | RequestOptions.Head | RequestOptions.Method | RequestOptions.Header | RequestOptions.TimeCondition | RequestOptions.Append | RequestOptions.Cookie | RequestOptions.Credentials | RequestOptions.BearerToken;

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes { get; } = ["az", "abfs", "abfss"];

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if ((AzureStorageRequestMethod.RefusalOf(context) ?? AzureStorageByteRangeRefusal.RefusalOf(context)) is { } refusal)
        {
            return TransferResult.Failure(CurlExitCode.NotBuiltIn, refusal);
        }

        AzureStorageHttpHeadReporter headReporter = new(context.Events, context.HeaderOutput);
        WriteCountingStream counted = new(context.Output);
        return await WholeResultTransfer.RunWithinMaxFileSizeAsync(context, counted, output => TransferAndReportAsync(context, output, counted, headReporter), failure => failure with { Report = headReporter.ReportWith(counted.BytesWritten) });
    }

    private async ValueTask<TransferResult> TransferAndReportAsync(ITransferContext context, Stream output, WriteCountingStream counted, AzureStorageHttpHeadReporter headReporter)
    {
        try
        {
            AzureStorageEndpoint endpoint = AzureStorageUrlMapping.Map(new Uri(context.Url.OriginalString));
            AzureStorageClient.RefuseNonUtf8(endpoint);
            headReporter.ReportServer(endpoint.Host, endpoint.Port);
            AzureStorageCredential credential = AzureStorageCredential.Choose(context.Http?.BearerToken, environment, context.Credentials);
            AzureStorageClient client = new(new SslRequiredConnector(connector, context), context, new AzureStorageRequestAuthorizer(context.TimeProvider), credential, headReporter);
            context.Progress.ReportTransferStarted();
            long downloaded = await TransferAsync(context, client, endpoint, output);
            return TransferResult.Success(downloaded) with { Report = headReporter.ReportWith(context.Upload is null ? downloaded : 0), SourceLastWriteUnixSeconds = headReporter.LastModifiedUnixSeconds };
        }
        catch (AzureStorageRequestException failure)
        {
            return TransferResult.Failure(ExitCodeOf(failure.Failure), failure.Message) with { Report = headReporter.ReportWith(counted.BytesWritten) };
        }
        catch (AzureStorageTransferException failure)
        {
            return TransferResult.Failure(failure.ExitCode, failure.Message, counted.BytesWritten) with { Report = headReporter.ReportWith(counted.BytesWritten) };
        }
        catch (AzureStorageHttpException failure)
        {
            return TransferResult.Failure(ExitCodeOf(failure.Failure), failure.Message, counted.BytesWritten) with { Report = headReporter.ReportWith(counted.BytesWritten) };
        }
    }

    private Task<long> TransferAsync(ITransferContext context, AzureStorageClient client, AzureStorageEndpoint endpoint, Stream output)
    {
        if (context.Url.Scheme != "az")
        {
            return new AzureDataLakeOperations(client, blockSize, context.Url.Scheme).TransferAsync(endpoint, context.Upload, output);
        }

        AzureBlobOperations operations = new(client, blockSize, maxBlockCount);
        return context.Http?.CustomMethod == "DELETE" ? operations.DeleteAsync(endpoint) : operations.TransferAsync(endpoint, context.Upload, output);
    }

    private static CurlExitCode ExitCodeOf(AzureStorageHttpFailure failure) =>
        failure switch
        {
            AzureStorageHttpFailure.ReceiveFailed => CurlExitCode.RecvError,
            AzureStorageHttpFailure.SendFailed => CurlExitCode.SendError,
            AzureStorageHttpFailure.BodyShort => CurlExitCode.PartialFile,
            _ => CurlExitCode.WeirdServerReply,
        };

    private static CurlExitCode ExitCodeOf(AzureStorageRequestFailure failure) =>
        failure is AzureStorageRequestFailure.InvalidSasToken or AzureStorageRequestFailure.InvalidBearerToken or AzureStorageRequestFailure.InvalidSharedKey
            ? CurlExitCode.LoginDenied
            : CurlExitCode.UrlMalformat;
}
