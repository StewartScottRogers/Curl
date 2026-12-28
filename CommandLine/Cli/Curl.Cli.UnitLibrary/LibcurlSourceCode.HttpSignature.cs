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

        int algorithm = HttpSignatureAlgorithmNumber(options.HttpSignatureAlgorithm);
        if (!HasKeyAndKeyId(options) || algorithm == 0)
        {
            return [StopSetopts(variables)];
        }

        List<string> lines = [Setopt("CURLOPT_HTTPSIG_ALGORITHM", $"{algorithm}L")];
        AddStringIf(lines, "CURLOPT_HTTPSIG_HEADERS", options.HttpSignatureHeaders);
        lines.Add(Setopt("CURLOPT_HTTPSIG_KEYID", QuoteCString(options.HttpSignatureKeyId!)));
        lines.Add(HttpSignatureKeyLine(transfer, variables));
        return lines;
    }

    private static bool HasKeyAndKeyId(CommandLineOptions options) =>
        options.HttpSignatureKey is not null && options.HttpSignatureKeyId is not null;

    /// <summary>
    /// <c>CURLOPT_HTTPSIG_KEY</c>: the key as given, or its <c>@file</c>'s text, line endings removed; the stop of the
    /// setopts when the file gave none.
    /// </summary>
    private static string HttpSignatureKeyLine(LibcurlTransfer transfer, LibcurlSourceVariables variables)
    {
        string given = transfer.Options.HttpSignatureKey!;
        string? key = given.StartsWith('@') ? transfer.HttpSignatureKeyText : given;
        return key is null
            ? StopSetopts(variables)
            : Setopt("CURLOPT_HTTPSIG_KEY", QuoteCString(key.Replace("\r", string.Empty).Replace("\n", string.Empty)));
    }

    private static bool IsHttpSignatureRequested(CommandLineOptions options) =>
        options.HttpSignatureAlgorithm is not null
        || options.HttpSignatureKey is not null
        || options.HttpSignatureKeyId is not null
        || options.HttpSignatureHeaders is not null;

    /// <summary>
    /// libcurl's <c>CURLHTTPSIG_*</c> number of an algorithm's name, in any case, <c>ed25519</c> when none is given;
    /// 0 for one it does not support.
    /// </summary>
    private static int HttpSignatureAlgorithmNumber(string? name) =>
        name is null || name.Equals("ed25519", StringComparison.OrdinalIgnoreCase) ? 1
        : name.Equals("hmac-sha256", StringComparison.OrdinalIgnoreCase) ? 2
        : 0;
}
