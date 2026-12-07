---
id: BL-6469
title: Route coap, coaps, dns over UDP and QUIC, and webtransport through a SOCKS5 -x proxy with UDP ASSOCIATE (RFC 1928 section 7) instead of refusing them
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6460]
touches: [Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Transport/DnsQueryTransportSelection.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/WebTransportProtocolHandler.cs, Transfer/Networking, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Client/DnsQueryProtocolHandler.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitTests/Client/CoapProxyRefusalTests.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitTests/Client/DnsQueryProxyRouteTests.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitTests/WebTransportProxyRefusalTests.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/IConnector.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ProxyDatagramRoute.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/Socks5ProxyUdpAssociateConnector.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/ProxyDatagramRouteTests.cs, Hosts/Curl/Curl.Console.IntegrationTests/CurlSocks5UdpAssociateIntegrationTests.cs, Hosts/Curl/Curl.Console.IntegrationTests/Socks5UdpAssociateStandInProxy.cs, Documentation/Planning/Decisions/ADR-1546-udp-extended-protocols-never-bypass-the-selected-proxy.md, Documentation/Planning/Decisions/README.md]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6469 — Route coap, coaps, dns over UDP and QUIC, and webtransport through a SOCKS5 -x proxy with UDP ASSOCIATE (RFC 1928 section 7) instead of refusing them

## Goal

`curl -x socks5://proxy:port coap://host/`, `coaps://`, `dns://` (default UDP and `--dns-transport quic`) and `webtransport://` send their datagrams through the SOCKS5 proxy with UDP ASSOCIATE (RFC 1928 section 7), instead of the exit 97 refusal BL-6460 put in place.

## Context

BL-6460 (EXT-153) stopped these UDP-based extended protocols from bypassing `-x` / `ALL_PROXY`: coap, coaps, webtransport and `--dns-transport quic` now fail with exit 97 when a proxy is selected and `--masque` is not given, and a default UDP `dns://` query goes over TCP through the proxy's tunnel. ADR-1546 records that as the interim decision; the standing rule is a complete reimplementation, so a SOCKS5 proxy should carry the datagrams. BL-6468 does the same for HTTP proxies with CONNECT-UDP.

Where to start: the SOCKS5 handshake lives in `Transfer/Networking/Curl.Networking.UnitLibrary` (the TCP connector's tunnel). UDP ASSOCIATE needs a TCP control connection held open for the association's life and a datagram channel that wraps each datagram in the RFC 1928 section 7 header (RSV, FRAG 0, ATYP, DST.ADDR, DST.PORT) to the relay address the proxy returns, exposed as an `IProxyDatagramConnector`, which the three handlers already accept. `socks5h://` hands the proxy the host name. SOCKS4 has no UDP; it stays refused. Test against RFC 1928, not against real curl (extended protocols, ADR-0999).

## Acceptance criteria

- [x] With an in-process SOCKS5 stand-in as `-x socks5://127.0.0.1:<port>`, `coap://` and a UDP `dns://` query complete through a UDP ASSOCIATE relay with exit 0, and no datagram reaches the target directly.
- [x] `socks5h://` sends the target's host name in DST.ADDR (ATYP 3) and resolves nothing locally.
- [x] `-x socks4://` keeps BL-6460's exit 97 refusal for these schemes; ADR-1546 is updated (or superseded) to say what now goes through the proxy.
- [x] A focused unit test in each changed library's own `.UnitTests` project pins the routing, platform-neutral, and the four quality gates hold.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: BL-6460 refused every proxied UDP transfer and BL-6468 lifted that only for HTTP proxies; nothing opened a SOCKS5 UDP association. `ProxyDatagramRoute.ConnectorFor` gave a SOCKS5 transfer the direct datagram connector, so the handlers refused it with exit 97 (and UDP dns fell back to TCP).
- Fix, extending BL-6468's design rather than a parallel one: `TcpConnector.OpenUdpTunnelAsync` (the `IConnector` method BL-6468 added, already forwarded by the engine, pooling and certificate-check connectors) now opens a UDP ASSOCIATE association for a SOCKS5/SOCKS5h proxy (`TcpConnector.Socks5UdpAssociation.cs`): proxy resolve and dial under `--connect-timeout`, the same greeting/authentication as the SOCKS5 TCP tunnel (`Socks5Handshake.AssociateUdpAsync`, sharing `AuthenticateThenRequestAsync` with `RunAsync`), request from 0.0.0.0:0, relay from the reply (unspecified address -> the proxy's; ATYP 3 relay resolved), and `Socks5UdpRelayChannel`, which prepends the RFC 1928 section 7 header and strips/drops on receive. `ProxyDatagramRoute` routes SOCKS5/SOCKS5h to the new `Socks5ProxyUdpAssociateConnector` (Abstractions). SOCKS4/4a still route to the direct connector and are refused. Refusal texts in coap, dns and webtransport now name the SOCKS5 route. ADR-1546 amended; Networking CLAUDE.md updated.
- `touches` widened: Abstractions files (ProxyDatagramRoute, IConnector doc, the new connector and its tests), the three handler test files, DnsQueryProtocolHandler doc comment, Console integration tests, ADR-1546 and the ADR README.
- Measured/verified: extension, so tested against RFC 1928, not real curl (ADR-0999). `CurlSocks5UdpAssociateIntegrationTests` (7 cases, all pass locally) runs the composed curl against a loopback SOCKS5 stand-in (`Socks5UdpAssociateStandInProxy`, C#): coap GET and UDP dns via `socks5://` exit 0 with nothing on the target socket; `socks5h://` with `coap://coap-target.invalid/` sends ATYP 3 + name and exits 0; `socks4://` exits 97 for coap, coaps, dns quic and webtransport. BL-6468's `CurlUdpProxyTunnelIntegrationTests` still pass.
- Not verified: webtransport and `--dns-transport quic` completing a full QUIC handshake through a real SOCKS5 relay (unit tests pin their routing to the relay only); GSS-API authentication for UDP ASSOCIATE (shares the TCP tunnel's tested code path); the relay socket ignores `--interface`/`--local-port` (default `UdpChannelOpener`).
- Tests: Networking.UnitTests 5416 passed (36 new/changed SOCKS5 UDP tests), Abstractions 1785, Coap 323, DnsQuery 294, WebTransport 99. Measure-CodeQuality: all five libraries 100% line/branch, max complexity 10, 0 failing members.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: c9d32ae4 5aa0c1c4 a70ea3fc ff8eb9ba efc6e1b7.
- 2026-12-05: Doing -> Done. coap, coaps, dns (UDP and QUIC) and webtransport go through a SOCKS5 -x proxy's UDP ASSOCIATE relay; SOCKS4 still exits 97
