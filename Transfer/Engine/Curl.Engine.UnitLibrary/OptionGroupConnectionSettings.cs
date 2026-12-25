using System.Net.Sockets;
using Curl.Api.Options.Authentication;
using Curl.Api.Options.Http;
using Curl.Api.Options.Network;
using Curl.Api.Options.Proxy;
using Curl.Api.Options.Tls;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// What one <c>-:</c>/<c>--next</c> option group opens its connections with, beyond what the
/// <see cref="ConnectTarget" /> names: a connection an earlier group left in the run's
/// <see cref="ConnectionCache" /> is reused by a later group only when the two groups' settings are
/// equal, as curl 8.21.0 reuses one only when <c>Curl_ssl_config_matches</c> and its other
/// connection checks agree (ADR-0285, BL-754). The <c>--connect-to</c> values are not compared
/// here: the pool key holds the host and port a mapping dials (<c>ConnectionPoolKey.ConnectToAuthority</c>),
/// so groups whose mappings reach the same place share a connection, as curl 8.22.0's do (test2051, BL-2164).
/// Nor are the HTTP version options and the ALPN list they offer: curl 8.22.0 compares the version a
/// connection speaks with the versions the asking group allows, which the pool does
/// (<see cref="PoolingConnector.ReusableHttpVersions" />, ADR-1491). Nor is <c>--no-alpn</c>, which
/// <c>Curl_ssl_conn_config_match</c> leaves out, so a group given it reuses a connection one without it
/// opened, over TLS or not (ADR-1496). The <c>--delegation</c> level is compared for every connection, whatever its
/// protocol and authentication, as curl 8.24.0's <c>url.c</c> compares <c>gssapi_delegation</c> (BL-7076, ADR-1756).
/// </summary>
/// <param name="Tls">The origin's TLS options (<see cref="TlsClientOptionsMapping.Of" />).</param>
/// <param name="ProxyTls">The HTTPS proxy's TLS options (<see cref="TlsClientOptionsMapping.ProxyOf" />).</param>
/// <param name="UnixSocket">The <c>--unix-socket</c> or <c>--abstract-unix-socket</c>, or <see langword="null" />.</param>
/// <param name="LocalBinding">The <c>--interface</c> and <c>--local-port</c> binding, or <see langword="null" />.</param>
/// <param name="AddressFamily">The <c>-4</c>/<c>-6</c> choice.</param>
/// <param name="HaproxyProtocol">The PROXY protocol line's settings, or <see langword="null" />.</param>
/// <param name="PreProxy">The <c>--preproxy</c>, or <see langword="null" />.</param>
/// <param name="Socks5AuthenticationRequired">Whether <c>CURLAUTH_ONLY</c> is set on <c>CURLOPT_SOCKS5_AUTH</c>: a connection that did not authenticate to the SOCKS5 proxy is not reused for it (test1744).</param>
/// <param name="SslLevel">Whether the group asks for TLS on a cleartext scheme: a cleartext HTTP connection never serves a group that requires it (<c>--ssl-reqd</c>, <c>--ftp-ssl-control</c>, BL-6236), and an <c>ftp://</c> control connection is compared by its TLS options for a group that asks for it at all (BL-7098).</param>
/// <param name="Delegation">The group's <c>--delegation</c> level.</param>
/// <param name="ExtensionConnection">The extension option that supplies the group's connections with its value, such as <c>--wireguard wg.conf</c>, or <see langword="null" />: a connection opened past a tunnel never serves a group that asked for one, nor the other way round (ADR-1813).</param>
internal sealed record OptionGroupConnectionSettings(
    TlsClientOptions Tls,
    TlsClientOptions ProxyTls,
    UnixSocketAddress? UnixSocket,
    LocalBinding? LocalBinding,
    AddressFamily AddressFamily,
    HaproxyProtocolHeader? HaproxyProtocol,
    ProxyEndpoint? PreProxy,
    bool Socks5AuthenticationRequired = false,
    TransportSecurityLevel SslLevel = TransportSecurityLevel.None,
    GssApiDelegation Delegation = GssApiDelegation.None,
    string? ExtensionConnection = null) : IPoolingConfiguration
{
    /// <summary>Reads the settings of one option group.</summary>
    /// <param name="tool">The curl tool's own settings, for its <c>--ssl-sessions</c> option.</param>
    /// <param name="network">The option group's network options, for its socket, binding and IP version.</param>
    /// <param name="tls">The option group's TLS options, for the target's and the HTTPS proxy's handshakes.</param>
    /// <param name="http">The option group's HTTP options, which the TLS mappings take the ALPN setting from.</param>
    /// <param name="proxy">The option group's proxy options, for its pre-proxy and HAProxy line.</param>
    /// <param name="authentication">The option group's authentication options, for its <c>--delegation</c> level.</param>
    /// <returns>The settings, with <see cref="TlsClientOptions.UseAlpn" /> left on whatever
    /// <c>--no-alpn</c> says, and the certificate and key types upper-cased, as curl 8.22.0's
    /// <c>match_ssl_primary_config</c> compares <c>cert_type</c> and <c>key_type</c> with
    /// <c>curl_strequal</c>, so <c>PEM</c> and <c>pem</c> share a connection (BL-2974).</returns>
    internal static OptionGroupConnectionSettings Of(EngineToolOptions tool, EasyNetworkOptions network, EasyTlsOptions tls, EasyHttpOptions http, EasyProxyOptions proxy, EasyAuthenticationOptions? authentication = null) =>
        new(
            AsCompared(TlsClientOptionsMapping.Of(tls, http.SslEnableAlpn, tool.SslSessionsFile, http.HttpVersion, tracesHandshakeMessages: tool.TracesTransfer)),
            AsCompared(TlsClientOptionsMapping.ProxyOf(tls, http.SslEnableAlpn, tracesHandshakeMessages: tool.TracesTransfer)),
            EngineComposition.UnixSocketOf(network),
            EngineComposition.LocalBindingOf(network),
            EngineComposition.AddressFamilyOf(network),
            EngineComposition.HaproxyProtocolOf(proxy),
            EngineComposition.PreProxyOf(proxy),
            proxy.Socks5Authentication.HasFlag(Socks5Authentication.Only),
            ManagedEasyTransfer.SslLevelOf(network.UseSsl),
            authentication?.GssApiDelegation ?? GssApiDelegation.None);

    private static readonly TlsClientOptions UncomparedTls = new();

    /// <summary>
    /// Gives these settings as two connections must share them for a connection to one target to serve another:
    /// the origin's TLS options only when the target uses TLS or may be secured in place, and the HTTPS proxy's only
    /// when the connection goes through a TLS proxy, as curl 8.23.0 compares TLS settings only for a connection that
    /// uses TLS, so <c>--next -k</c> after a cleartext <c>http://</c> transfer reuses its connection. FTP keeps the
    /// control connection <c>AUTH</c> secured, so a group without <c>-k</c>, or with another <c>--cacert</c> or
    /// <c>--pinnedpubkey</c>, never runs on one a <c>-k</c> group secured, as in curl 8.24.0 (BL-7098).
    /// <see cref="SslLevel" /> itself is left out: FTP compares it with the login it keeps, and for HTTP it only bars
    /// a cleartext connection (<see cref="RequiresNewConnectionFor" />).
    /// </summary>
    /// <param name="target">The target a connection is asked for.</param>
    /// <returns>The settings to compare.</returns>
    public object? ComparedFor(ConnectTarget target) =>
        this with
        {
            Tls = target.UseTls || KeepsConnectionSecuredInPlace(target) ? Tls : UncomparedTls,
            ProxyTls = target.UseTls || target.Proxy?.Kind == ProxyKind.Https ? ProxyTls : UncomparedTls,
            SslLevel = TransportSecurityLevel.None,
        };

    /// <summary>
    /// Gives whether a group that requires TLS (<c>--ssl-reqd</c>, <c>--ftp-ssl-control</c>) asks for a connection
    /// to a cleartext HTTP target: curl 8.23.0 never reuses a connection that did not upgrade to TLS for it,
    /// though a later group without the option reuses the connection it opens (BL-6236).
    /// </summary>
    /// <param name="target">The target a connection is asked for.</param>
    /// <returns><see langword="true" /> for a cleartext HTTP target of a group that requires TLS.</returns>
    public bool RequiresNewConnectionFor(ConnectTarget target) => SslLevel == TransportSecurityLevel.Required && target.PoolScheme == "http";

    private bool KeepsConnectionSecuredInPlace(ConnectTarget target) => SslLevel != TransportSecurityLevel.None && target.PoolScheme == "ftp";

    private static TlsClientOptions AsCompared(TlsClientOptions options) =>
        options with
        {
            UseAlpn = true,
            CertificateType = options.CertificateType?.ToUpperInvariant(),
            PrivateKeyType = options.PrivateKeyType?.ToUpperInvariant(),
        };
}
