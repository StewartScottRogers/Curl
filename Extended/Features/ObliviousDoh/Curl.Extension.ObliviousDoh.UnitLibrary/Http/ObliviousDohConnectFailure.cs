namespace Curl.Extension.ObliviousDoh.Http;

/// <summary>Why an exchange with the proxy or the target did not start.</summary>
public enum ObliviousDohConnectFailure
{
    /// <summary>The connection opened, or the exchange failed after it did.</summary>
    None,

    /// <summary>The connection could not be made: the name did not resolve, the server refused it or the handshake failed.</summary>
    Unreachable,

    /// <summary>The server's certificate was not trusted (curl's exit 60, 58 or 83).</summary>
    CertificateNotTrusted,
}
