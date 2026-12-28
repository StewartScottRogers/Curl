using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Composition;

/// <summary>
/// An extended protocol's handler whose upload is held to the length it had when the transfer started, as curl holds a
/// <c>-T</c> file over HTTP (ADR-2004): a file that shrinks ends the transfer with exit 26 and curl's message, whatever the
/// handler made of the failed read, and bytes added to a file that grows are not sent.
/// </summary>
/// <param name="extensionHandler">The extension's handler.</param>
internal class StartLengthUploadProtocolHandler(IProtocolHandler extensionHandler) : IProtocolHandler
{
    /// <summary>Gets the extension's handler.</summary>
    internal IProtocolHandler ExtensionHandler => extensionHandler;

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes => extensionHandler.SupportedSchemes;

    /// <summary>
    /// Wraps <paramref name="extensionHandler" />, keeping it an <see cref="IAuthorizationRefusingProtocolHandler" /> when it is
    /// one; an <see cref="IUploadLengthCheckingProtocolHandler" /> checks its uploads itself and is given back as it is.
    /// </summary>
    /// <param name="extensionHandler">The extension's handler.</param>
    /// <returns>The handler to run.</returns>
    internal static IProtocolHandler Around(IProtocolHandler extensionHandler) => extensionHandler switch
    {
        IUploadLengthCheckingProtocolHandler => extensionHandler,
        IAuthorizationRefusingProtocolHandler => new AuthorizationRefusing(extensionHandler),
        _ => new StartLengthUploadProtocolHandler(extensionHandler),
    };

    /// <inheritdoc />
    public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) =>
        StartLengthUploadStream.Around(context.Upload) is { } upload
            ? UploadAsync(context.WithUpload(upload), upload)
            : extensionHandler.ExecuteAsync(context);

    /// <inheritdoc />
    public ValueTask TransferChainFinishedAsync(ITransferContext first, TransferResult result) =>
        extensionHandler.TransferChainFinishedAsync(first, result);

    // A handler may report the failed read as its own failure, or let it through in any exception: either way the upload is the cause.
    private async ValueTask<TransferResult> UploadAsync(ITransferContext context, StartLengthUploadStream upload)
    {
        try
        {
            TransferResult result = await extensionHandler.ExecuteAsync(context).ConfigureAwait(false);
            return upload.Shortfall is { } shortfall
                ? TransferResult.Failure(CurlExitCode.ReadError, shortfall, result.BytesTransferred) with { Report = result.Report }
                : result;
        }
        catch (Exception) when (upload.Shortfall is not null)
        {
            return TransferResult.Failure(CurlExitCode.ReadError, upload.Shortfall);
        }
    }

    private sealed class AuthorizationRefusing(IProtocolHandler extensionHandler)
        : StartLengthUploadProtocolHandler(extensionHandler), IAuthorizationRefusingProtocolHandler;
}
