namespace Curl.Extension.Abstractions.Transfer;

/// <summary>Finds the context an extension's hook made for its own handler, whatever was wrapped around it since.</summary>
public static class TransferContextSearch
{
    /// <summary>
    /// Gives <paramref name="context" />, or the first context inside its <see cref="IWrappingTransferContext" /> wrappers, that is
    /// a <typeparamref name="TContext" />.
    /// </summary>
    /// <typeparam name="TContext">The context the extension's hook made.</typeparam>
    /// <param name="context">The context the handler was given.</param>
    /// <returns>The context, or <see langword="null" /> when the hook made none.</returns>
    public static TContext? FindContext<TContext>(this ITransferContext context)
        where TContext : class, ITransferContext
    {
        ITransferContext? candidate = context;
        while (candidate is not null and not TContext)
        {
            candidate = (candidate as IWrappingTransferContext)?.Inner;
        }

        return candidate as TContext;
    }
}
