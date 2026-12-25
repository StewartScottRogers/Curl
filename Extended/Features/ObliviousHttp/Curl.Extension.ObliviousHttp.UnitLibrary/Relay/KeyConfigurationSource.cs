using Curl.Extension.Abstractions.Connection;
using Curl.Extension.ObliviousHttp.Encapsulation;

namespace Curl.Extension.ObliviousHttp.Relay;

/// <summary>
/// Gives the gateway's <c>application/ohttp-keys</c> bytes (RFC 9458 section 3.2): read from the file
/// <c>--ohttp-keys</c> names, or fetched with GET from the http:// or https:// URL it names.
/// </summary>
internal static class KeyConfigurationSource
{
    /// <summary>Gives the key configuration bytes from <paramref name="keys" />.</summary>
    /// <param name="keys">The file or URL <c>--ohttp-keys</c> gave.</param>
    /// <param name="context">The transfer.</param>
    /// <param name="selectProxy">Chooses the proxy a URL is fetched through.</param>
    /// <param name="next">Curl's handler, which fetches a URL.</param>
    /// <exception cref="ObliviousTransferException">The file cannot be read (exit 26) or the fetch failed.</exception>
    public static async Task<byte[]> ReadAsync(string keys, ITransferContext context, EndpointProxySelector selectProxy, Func<ITransferContext, ValueTask<TransferResult>> next) =>
        IsUrl(keys)
            ? await FetchAsync(HookRequest.ParseUrl(keys, ObliviousHttpExtension.KeysOption.Name), context, selectProxy, next)
            : await ReadFileAsync(keys, context.CancellationToken);

    private static bool IsUrl(string keys) =>
        keys.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || keys.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    private static Task<byte[]> FetchAsync(CurlUrl url, ITransferContext context, EndpointProxySelector selectProxy, Func<ITransferContext, ValueTask<TransferResult>> next) =>
        HookRequest.SendAsync(new HookRequest("gateway", url, "GET", [], null, ObliviousHttpMediaTypes.KeyConfigurations), context, selectProxy, next);

    private static async Task<byte[]> ReadFileAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllBytesAsync(path, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw ObliviousTransferException.Failing(CurlExitCode.ReadError, $"Failed to read the Oblivious HTTP key configuration file {path}");
        }
    }
}
