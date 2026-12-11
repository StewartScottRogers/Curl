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
    /// The query keys whose values are credentials: presigned-URL and SAS signatures, and OAuth and
    /// API-key parameters, matched without regard to case.
    /// </summary>
    private static readonly HashSet<string> CredentialKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "AWSAccessKeyId", "Signature", "sig", "X-Goog-Signature", "X-Amz-Signature", "X-Amz-Credential", "X-Amz-Security-Token",
        "access_token", "refresh_token", "id_token", "client_secret", "api_key", "apikey", "password",
        "token", "auth_token", "secret", "access_key",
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

    private static string RedactedParameter(string parameter)
    {
        int equals = parameter.IndexOf('=');
        return equals >= 0 && CredentialKeys.Contains(parameter[..equals]) ? parameter[..(equals + 1)] + RedactedValue : parameter;
    }
}
