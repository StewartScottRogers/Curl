namespace Curl.Extended.Protocol.AzureStorage.Requests;

/// <summary>
/// Where an Azure Storage URL's request goes: to <see cref="Host"/> on <see cref="Port"/>, over TLS unless <see cref="UseTls"/> is
/// <see langword="false"/>, which only an <c>abfs://</c> URL gives (ADR-1591).
/// </summary>
/// <param name="Host">The service endpoint's host, such as <c>account.blob.core.windows.net</c>.</param>
/// <param name="Path">The resource path, percent-encoded, such as <c>/container/blob</c>; <c>/</c> for the account itself.</param>
/// <param name="Query">The URL's query without its <c>?</c>, or empty for none.</param>
/// <param name="Port">The TCP port the URL names, or <see cref="DefaultPort"/> (<see cref="PlainDefaultPort"/> when <paramref name="UseTls"/> is <see langword="false"/>) when it names none.</param>
/// <param name="AccountInPath">Whether <paramref name="Path"/> starts with the account name, as on a path-style emulator such as Azurite.</param>
/// <param name="UseTls">Whether the connection is wrapped in TLS: <see langword="true"/> for <c>az</c> and <c>abfss</c>, <see langword="false"/> for <c>abfs</c>.</param>
public sealed record AzureStorageEndpoint(string Host, string Path, string Query, int Port = AzureStorageEndpoint.DefaultPort, bool AccountInPath = false, bool UseTls = true)
{
    /// <summary>The HTTPS port used when a TLS URL names no port.</summary>
    public const int DefaultPort = 443;

    /// <summary>The HTTP port used when a plain-HTTP (<c>abfs</c>) URL names no port.</summary>
    public const int PlainDefaultPort = 80;

    /// <summary>Gets the <c>Host</c> header value: the host, with <c>:port</c> only when the port is not the scheme's default (443 over TLS, 80 in plain HTTP).</summary>
    public string HostHeader => Port == (UseTls ? DefaultPort : PlainDefaultPort) ? Host : Host + ":" + Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
