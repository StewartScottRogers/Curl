using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// What a <see cref="ManagedCurlEngine" /> built for the conformance harness dials and resolves through in place
/// of sockets, as <c>Curl.Console</c>'s dialing <c>CurlComposition.CreateRunner</c> takes them (ADR-0658): every
/// TCP dial goes through <see cref="TcpDialer" />, so the <see cref="TcpConnector" />'s proxy, TLS and connect code
/// stays in the path, every name is resolved by <see cref="DnsResolver" />, every UDP and QUIC channel opens
/// through <see cref="DatagramConnector" />, and FTP's active-mode data connections arrive through
/// <see cref="FtpListener" />. The hand-built TLS client does not follow the computer's Windows settings there (ADR-2042).
/// Production engines have none.
/// </summary>
/// <param name="TcpDialer">Opens each plaintext TCP connection the transfers' <see cref="TcpConnector" /> dials.</param>
/// <param name="DnsResolver">Resolves every host name the transfers look up.</param>
/// <param name="DatagramConnector">Opens the datagram protocols' channels and HTTP/3's QUIC channels.</param>
/// <param name="FtpListener">
/// Listens for FTP's active-mode (<c>CURLOPT_FTPPORT</c>) data connections, as the dialing runner's <c>ftpListener</c>
/// does; <see langword="null" /> for a <see cref="TcpConnectionListener" />.
/// </param>
/// <param name="UsesHandBuiltNtlm">
/// Whether NTLM is answered by the hand-built context on every platform, as curl's non-SSPI build answers it and as the
/// dialing runner's <c>usesHandBuiltNtlm</c> does (<see cref="EngineComposition.CreateDialingSecurityContextFactory" />,
/// BL-2635); <see langword="false" /> keeps SSPI's on Windows.
/// </param>
/// <param name="SuppliedSockets">
/// The in-memory connections the socket numbers a libtest's <c>CURLOPT_OPENSOCKETFUNCTION</c> returns stand for (its
/// socket pairs), each used as the transfer's connection in place of a dial, as libcurl uses the socket the callback
/// returns (ADR-1652); <see langword="null" /> when the harness supplies none, so every attempt dials.
/// </param>
internal sealed record EngineDialing(ITcpDialer TcpDialer, IDnsResolver DnsResolver, IDatagramConnector DatagramConnector, IConnectionListener? FtpListener = null, bool UsesHandBuiltNtlm = false, ISuppliedSocketConnections? SuppliedSockets = null);
