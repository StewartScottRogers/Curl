namespace Curl.Networking;

/// <summary>
/// The TLS library whose loading of a client certificate <see cref="ClientCertificateLoader" /> matches, where the libraries curl is
/// built with differ (ADR-1892, ADR-1893).
/// </summary>
internal enum ClientCertificateLibrary
{
    /// <summary>OpenSSL, which curl's Linux and macOS builds use.</summary>
    OpenSsl,

    /// <summary>LibreSSL, with which curl's Windows build dials HTTP/3.</summary>
    LibreSsl,

    /// <summary>Schannel, with which curl's Windows build dials TCP.</summary>
    Schannel,
}
