namespace Curl.Cli;

/// <summary>
/// Takes an option group's CA certificates from the environment when the command line names none, as
/// curl 8.22.0's tool does in <c>transfer_per_config</c> and <c>cacertpaths</c> (<c>src/tool_operate.c</c>,
/// ADR-0682): with no <c>--cacert</c> or <c>--capath</c>, and the server's certificate checked
/// (no <c>-k</c>, or a <c>--doh-url</c> without <c>--doh-insecure</c>), <c>CURL_CA_BUNDLE</c> sets the CA file;
/// without it, <c>SSL_CERT_DIR</c> sets the CA folder and <c>SSL_CERT_FILE</c> the CA file. curl's Schannel
/// build, which Curl matches on Windows over TCP, reads none of the three; curl's LibreSSL build, which Curl
/// matches there over HTTP/3, reads them alike, so there they are set for HTTP/3 alone (ADR-1896).
/// </summary>
internal static class CaCertificateEnvironment
{
    /// <summary>The variable that names the CA file before the other two.</summary>
    internal const string CurlCaBundleVariableName = "CURL_CA_BUNDLE";

    /// <summary>The variable that names the CA folder when <c>CURL_CA_BUNDLE</c> is not set.</summary>
    internal const string SslCertDirVariableName = "SSL_CERT_DIR";

    /// <summary>The variable that names the CA file when <c>CURL_CA_BUNDLE</c> is not set.</summary>
    internal const string SslCertFileVariableName = "SSL_CERT_FILE";

    /// <summary>
    /// Sets <paramref name="group"/>'s <see cref="CommandLineOptions.CaCertificateFile"/> and
    /// <see cref="CommandLineOptions.CaCertificateDirectory"/> from the environment, verbatim, when curl's
    /// tool would, or on the Schannel build <see cref="CommandLineOptions.Http3CaCertificateFile"/> and
    /// <see cref="CommandLineOptions.Http3CaCertificateDirectory"/>; a variable set to the empty string counts as unset.
    /// Leaves the group as it is otherwise.
    /// </summary>
    /// <param name="group">One option group of a fully read command line.</param>
    internal static void Apply(CommandLineOptions group)
    {
        if (!ReadsEnvironment(group))
        {
            return;
        }

        (string? file, string? directory) = Locations(name => NullWhenEmpty(group.ReadEnvironmentVariable(name)));
        if (group.ActsAsWindowsSchannelBuild)
        {
            (group.Http3CaCertificateFile, group.Http3CaCertificateDirectory) = (file, directory);
        }
        else
        {
            (group.CaCertificateFile, group.CaCertificateDirectory) = (file, directory);
        }
    }

    private static (string? File, string? Directory) Locations(Func<string, string?> environment) =>
        environment(CurlCaBundleVariableName) is { } bundle
            ? (bundle, null)
            : (environment(SslCertFileVariableName), environment(SslCertDirVariableName));

    // A variable set to the empty string counts as unset: curl 8.22.0's OpenSSL build with an empty
    // SSL_CERT_DIR or SSL_CERT_FILE beside a usable one completes the transfer (GF-0097, ADR-0707).
    private static string? NullWhenEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static bool ReadsEnvironment(CommandLineOptions group) =>
        group.CaCertificateFile is null
        && group.CaCertificateDirectory is null
        && (!group.Insecure || (group.DohUrl is not null && !group.DohInsecure));
}
