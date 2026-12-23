namespace Curl.Extension.Abstractions.Transfer;

/// <summary>
/// Lets a transfer hook's <see cref="ITransferHook.ExecuteAsync(ITransferContext, Func{ITransferContext, ValueTask{TransferResult}})" />
/// see a response body as the server encoded it while curl's handler still decodes it for <c>--compressed</c>,
/// such as to check a digest RFC 9530 defines over the encoded bytes.
/// </summary>
public static class TransferContextContentCodedBodyTap
{
    /// <summary>Gives <paramref name="context" /> with <see cref="HttpRequestOptions.ContentCodedBodyTap" /> set to <paramref name="tap" />.</summary>
    /// <param name="context">The transfer the hook was given.</param>
    /// <param name="tap">The stream that is also written every content-coded body byte before it is decoded.</param>
    /// <returns>
    /// The same transfer with the tap in its HTTP options; <paramref name="context" /> itself for a transfer that is not HTTP.
    /// </returns>
    public static ITransferContext WithContentCodedBodyTap(this ITransferContext context, Stream tap)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(tap);
        return context.Http is null
            ? context
            : new HookedTransferContext(context, context.Output, context.HeaderOutput, context.DumpHeaderOutput, context.Http with { ContentCodedBodyTap = tap });
    }
}
