namespace Curl.Cli;

/// <summary>
/// The <c>--httpsig-*</c> lines of <see cref="LibcurlSourceCode" />, as curl 8.24.0's <c>httpsig_setopts</c>
/// writes them for an HTTP transfer (measured, BL-7519).
/// </summary>
public static partial class LibcurlSourceCode
{
    private const uint AuthHttpSignature = 0x100;

    /// <summary>
    /// <c>CURLOPT_HTTPSIG_ALGORITHM</c>, <c>_HEADERS</c>, <c>_KEYID</c> and <c>_KEY</c>. The setopts stop before all
    /// four without a key, a key id or a supported algorithm, and before the key when its <c>@file</c> gave none.
    /// </summary>
    private static List<string> HttpSignatureLines(LibcurlTransfer transfer, LibcurlSourceVariables variables)
    {
        CommandLineOptions options = transfer.Options;
        if (!IsHttpSignatureRequested(options))
        {
            return [];
        }

        int algorithm = HttpSignatureAlgorithmNumber(options.HttpSignatureAlgorithm ?? "ed25519");
        if (options.HttpSignatureKey is not { } key || options.HttpSignatureKeyId is not { } keyId || algorithm == 0)
        {
            return [StopSetopts(variables)];
        }

        List<string> lines = [Setopt("CURLOPT_HTTPSIG_ALGORITHM", $"{algorithm}L")];
        AddStringIf(lines, "CURLOPT_HTTPSIG_HEADERS", options.HttpSignatureHeaders);
        lines.Add(Setopt("CURLOPT_HTTPSIG_KEYID", QuoteCString(keyId)));
        lines.Add(HttpSignatureKeyLine(key.StartsWith('@') ? transfer.HttpSignatureKeyText : key, variables));
        return lines;
    }

    /// <summary><c>CURLOPT_HTTPSIG_KEY</c>, its line endings removed, or the stop of the setopts without a key.</summary>
    private static string HttpSignatureKeyLine(string? key, LibcurlSourceVariables variables) =>
        key is null
            ? StopSetopts(variables)
            : Setopt("CURLOPT_HTTPSIG_KEY", QuoteCString(key.Replace("\r", string.Empty).Replace("\n", string.Empty)));

    private static bool IsHttpSignatureRequested(CommandLineOptions options) =>
        options.HttpSignatureAlgorithm is not null
        || options.HttpSignatureKey is not null
        || options.HttpSignatureKeyId is not null
        || options.HttpSignatureHeaders is not null;

    /// <summary>libcurl's <c>CURLHTTPSIG_*</c> number of an algorithm's name, in any case; 0 for one it does not support.</summary>
    private static int HttpSignatureAlgorithmNumber(string name) =>
        name.Equals("ed25519", StringComparison.OrdinalIgnoreCase) ? 1
        : name.Equals("hmac-sha256", StringComparison.OrdinalIgnoreCase) ? 2
        : 0;
}
