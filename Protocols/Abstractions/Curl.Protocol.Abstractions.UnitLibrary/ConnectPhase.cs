namespace Curl.Protocol.Abstractions;

/// <summary>
/// What a pending connect is waiting for, which decides the words curl gives a time limit that ends it (BL-7551, ADR-2019).
/// </summary>
public enum ConnectPhase
{
    /// <summary>An address is being dialled, or the connector has told nothing.</summary>
    Dialling,

    /// <summary>The host name is being resolved.</summary>
    ResolvingName,

    /// <summary>The host name is being resolved over HTTPS (<c>--doh-url</c>).</summary>
    ResolvingNameOverHttps,

    /// <summary>The TCP connection is open and a proxy's reply to a <c>CONNECT</c> is awaited.</summary>
    AwaitingConnectReply,

    /// <summary>The TCP connection is open and a handshake runs over it, such as TLS or SOCKS.</summary>
    HandshakingOverTcp,
}
