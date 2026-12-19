namespace Curl.Protocol.Abstractions;

/// <summary>
/// Puts <see cref="RedactedValue" /> in place of the value of each credential parameter in the query of a
/// URL or relative reference before the diagnostic log writes it (ADR-0222 decision 7, ADR-1617).
/// </summary>
public static class CredentialQueryRedactor
{
    /// <summary>What a credential parameter's value is written as.</summary>
    public const string RedactedValue = "REDACTED";

    /// <summary>
    /// The one list of query keys whose values are credentials, written without "-" and "_" and matched without regard to
    /// case: presigned-URL and SAS signatures, and the OAuth (RFC 6750 section 2.3, RFC 6749) and API-key parameters. The
    /// diagnostic log and the OpenTelemetry <c>url.full</c> attribute both redact from it (ADR-0222 decision 7, ADR-1595, ADR-1617).
    /// </summary>
    private static readonly HashSet<string> CredentialKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "awsaccesskeyid", "signature", "sig", "xgoogsignature", "xamzsignature", "xamzcredential", "xamzsecuritytoken",
        "accesstoken", "refreshtoken", "idtoken", "clientsecret", "apikey", "password", "authtoken", "accesskey",
        "code", "key", "token", "secret",
    };

    /// <summary>
    /// Gives <paramref name="reference" /> with the value of each credential query parameter replaced by
    /// <see cref="RedactedValue" />, every key and every other byte kept; one with no query comes back unchanged.
    /// </summary>
    /// <param name="reference">An absolute URL or a relative reference.</param>
    /// <returns>The reference with no credential values in its query.</returns>
    public static string Redacted(string reference)
    {
        int queryStart = reference.IndexOf('?');
        if (queryStart < 0)
        {
            return reference;
        }

        int fragmentStart = reference.IndexOf('#', queryStart);
        int end = fragmentStart < 0 ? reference.Length : fragmentStart;
        IEnumerable<string> parameters = reference[(queryStart + 1)..end].Split('&').Select(RedactedParameter);
        return reference[..(queryStart + 1)] + string.Join('&', parameters) + reference[end..];
    }

    // Matching ignores the "-" and "_" separators, so ACCESS_TOKEN, Access-Token and accessToken are one key.
    private static string WithoutSeparators(string key) => key.Replace("-", "").Replace("_", "");

    private static string RedactedParameter(string parameter)
    {
        int equals = parameter.IndexOf('=');
        return equals >= 0 && CredentialKeys.Contains(WithoutSeparators(parameter[..equals])) ? parameter[..(equals + 1)] + RedactedValue : parameter;
    }
}
