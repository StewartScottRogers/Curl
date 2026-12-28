using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Composition;

/// <summary>
/// An extended protocol's handler with every control character of a failed transfer's messages written as <c>\xHH</c>,
/// so no byte a server sent can act on the terminal through an error message (ADR-1861). The transfer itself is
/// <paramref name="extensionHandler" />'s.
/// </summary>
/// <param name="extensionHandler">The extension's handler.</param>
internal class ControlCharacterEscapingProtocolHandler(IProtocolHandler extensionHandler) : IProtocolHandler
{
    /// <summary>Gets the extension's handler.</summary>
    internal IProtocolHandler ExtensionHandler => extensionHandler;

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes => extensionHandler.SupportedSchemes;

    /// <summary>
    /// Wraps <paramref name="extensionHandler" />, keeping it an <see cref="IAuthorizationRefusingProtocolHandler" />
    /// when it is one, which the transfer hooks ask (EXT-208).
    /// </summary>
    /// <param name="extensionHandler">The extension's handler.</param>
    /// <returns>The wrapped handler.</returns>
    internal static IProtocolHandler Around(IProtocolHandler extensionHandler) =>
        extensionHandler is IAuthorizationRefusingProtocolHandler
            ? new AuthorizationRefusing(extensionHandler)
            : new ControlCharacterEscapingProtocolHandler(extensionHandler);

    /// <inheritdoc />
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context) =>
        Escaped(RefusedOption(context) ?? await extensionHandler.ExecuteAsync(context).ConfigureAwait(false));

    /// <inheritdoc />
    public ValueTask TransferChainFinishedAsync(ITransferContext first, TransferResult result) =>
        extensionHandler.TransferChainFinishedAsync(first, result);

    // An option the scheme does not understand ends the transfer before the handler runs (ADR-2006).
    private TransferResult? RefusedOption(ITransferContext context) =>
        ((extensionHandler as StartLengthUploadProtocolHandler)?.ExtensionHandler ?? extensionHandler) is IDeclaresRequestOptions declared
            ? UnderstoodRequestOptionRefusal.RefusalOf(context, declared.UnderstoodRequestOptions)
            : null;

    private static TransferResult Escaped(TransferResult result) => result with
    {
        ErrorMessage = Escaped(result.ErrorMessage),
        WriteOutErrorMessage = Escaped(result.WriteOutErrorMessage),
    };

    private static string? Escaped(string? message) =>
        message is null ? null : ServerTextEscaping.EscapeControlCharacters(message);

    private sealed class AuthorizationRefusing(IProtocolHandler extensionHandler)
        : ControlCharacterEscapingProtocolHandler(extensionHandler), IAuthorizationRefusingProtocolHandler;
}
