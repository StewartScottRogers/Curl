using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions;

/// <summary>
/// The rule that keeps <c>--ssl-reqd</c> honest for an extension's URL scheme that runs in cleartext
/// (ADR-1704): the transfer ends with exit 64 before a connection is opened, so no credential or data is
/// sent. A handler that can start TLS when its server offers it decides that itself and uses
/// <see cref="Result" /> when the server offers none.
/// </summary>
public static class SslRequiredRefusal
{
    /// <summary>Gives the refusal of a transfer whose scheme cannot give the TLS <c>--ssl-reqd</c> asks for.</summary>
    /// <param name="context">The transfer.</param>
    /// <param name="tlsScheme">The scheme that is TLS, which is never refused, or <see langword="null" /> when the protocol has none.</param>
    /// <returns>Exit 64, or <see langword="null" /> when <c>--ssl-reqd</c> was not given or the URL's scheme is <paramref name="tlsScheme" />.</returns>
    public static TransferResult? RefusalOf(ITransferContext context, string? tlsScheme)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.SslLevel == TransportSecurityLevel.Required && !string.Equals(context.Url.Scheme, tlsScheme, StringComparison.OrdinalIgnoreCase)
            ? Result(context.Url.Scheme, tlsScheme)
            : null;
    }

    /// <summary>Gives the exit 64 failure that names the cleartext scheme and, when there is one, the TLS scheme to use.</summary>
    /// <param name="scheme">The URL's scheme.</param>
    /// <param name="tlsScheme">The scheme that is TLS, or <see langword="null" /> when the protocol has none.</param>
    /// <returns>The failure.</returns>
    public static TransferResult Result(string scheme, string? tlsScheme)
    {
        string advice = tlsScheme is null ? string.Empty : $"; use {tlsScheme}://";
        return TransferResult.Failure(CurlExitCode.UseSslFailed, $"Requested SSL level failed: {scheme}:// cannot give the TLS --ssl-reqd requires{advice}");
    }
}
