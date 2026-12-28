using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions.Transfer;

/// <summary>Ends a transfer from inside curl's handler, where a signer's headers are asked for, with <see cref="Result" />.</summary>
internal sealed class ExtensionHeaderRefusedException(TransferResult result) : Exception(result.ErrorMessage)
{
    public TransferResult Result { get; } = result;
}
