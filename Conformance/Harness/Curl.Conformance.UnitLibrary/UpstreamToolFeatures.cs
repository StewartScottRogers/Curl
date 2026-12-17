namespace Curl.Conformance;

/// <summary>The tool features a curl build has unless it disables them (<c>--libcurl</c> among them, since Curl writes the C program, BL-2862), <c>crypto</c>, which upstream derives from NTLM, Kerberos and SPNEGO, and <c>md5</c> and <c>sha256</c>, which the cases of curl 8.24.0 name beside <c>digest</c> and the AWS and httpsig signing, and <c>python</c>, which they name for upstream's Python DICT and telnet servers, here emulated.</summary>
internal static class UpstreamToolFeatures
{
    public static readonly string[] Names =
    [
        "crypto",
        "cookies",
        "proxy",
        "Mime",
        "manual",
        "DoH",
        "digest",
        "md5",
        "sha256",
        "python",
        "aws",
        "netrc",
        "verbose-strings",
        "large-time",
        "large-size",
        "sha512-256",
        "SSLpinning",
        "httpsig",
        "--libcurl",
    ];
}
