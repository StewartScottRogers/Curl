namespace Curl.Core.AltSvc;

/// <summary>
/// Decides whether an alternative's destination is a host name or IPv6 address, as curl
/// 8.24.0's <c>altsvc_valid_host</c> does ("altsvc: reject invalid destination hostnames").
/// </summary>
public static class AltSvcDestinationHost
{
    /// <summary>
    /// Whether <paramref name="host" /> is a valid destination: letters, digits and
    /// <c>- . _ ~</c> or bytes above 0x7F only (libcurl's <c>Curl_hostname_check</c>, with no
    /// double trailing dot and no lone dot), or an IPv6 address, which may be in brackets.
    /// </summary>
    /// <param name="host">The destination host as written.</param>
    /// <returns><see langword="true" /> when curl keeps the alternative.</returns>
    public static bool IsValid(ReadOnlySpan<char> host)
    {
        if (host.Length > 2 && host[0] == '[' && host[^1] == ']')
        {
            host = host[1..^1];
        }

        return IsHostName(host) || IsIpv6Address(host);
    }

    private static bool IsHostName(ReadOnlySpan<char> host) =>
        !host.EndsWith("..", StringComparison.Ordinal)
        && !host.SequenceEqual(".")
        && !HasInvalidCharacter(host);

    private static bool IsIpv6Address(ReadOnlySpan<char> host)
    {
        int zone = host.IndexOf('%');
        ReadOnlySpan<char> address = zone < 0 ? host : host[..zone];
        return address.Contains(':')
            && System.Net.IPAddress.TryParse(address, out _);
    }

    private static bool HasInvalidCharacter(ReadOnlySpan<char> host)
    {
        foreach (char character in host)
        {
            if (!IsHostNameCharacter(character))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsHostNameCharacter(char character) =>
        character >= 0x80 || char.IsAsciiLetterOrDigit(character) || "-._~".Contains(character);
}
