using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// How a bind and search ended, and the TLS library's text when the server ended the TLS connection under it without
/// <c>close_notify</c>. The OpenLDAP build writes both under <c>-v</c>, the TLS text first, and prints the TLS text alone as
/// the error, because curl keeps the first message a transfer fails with (measured with curl 8.24.0, BL-7344).
/// </summary>
/// <param name="Result">The result the LDAP layer gives the transfer.</param>
/// <param name="MissingCloseNotifyText">The TLS library's text, or <see langword="null" /> when the TLS connection did not end that way.</param>
internal readonly record struct LdapSearchOutcome(TransferResult Result, string? MissingCloseNotifyText = null)
{
    /// <summary>Gets the result curl ends the transfer with: <see cref="Result" />, its message replaced by the TLS library's when there is one.</summary>
    public TransferResult PrintedResult => MissingCloseNotifyText is { } text ? Result with { ErrorMessage = text } : Result;
}
