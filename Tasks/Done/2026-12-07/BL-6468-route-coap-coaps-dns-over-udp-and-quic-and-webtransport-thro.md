---
id: BL-6468
title: Route coap, coaps, dns over UDP and QUIC, and webtransport through an HTTP -x proxy with CONNECT-UDP (RFC 9298) instead of refusing them
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6460]
touches: [Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Transport/DnsQueryTransportSelection.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/WebTransportProtocolHandler.cs, Extended/Composition]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6468 — Route coap, coaps, dns over UDP and QUIC, and webtransport through an HTTP -x proxy with CONNECT-UDP (RFC 9298) instead of refusing them

## Goal

`curl -x http://proxy:port coap://host/`, `coaps://`, `dns://` (default UDP and `--dns-transport quic`) and `webtransport://` send their datagrams through the HTTP or HTTPS proxy as a CONNECT-UDP tunnel (RFC 9298: `GET /.well-known/masque/udp/<host>/<port>/` with `Upgrade: connect-udp`, or extended CONNECT over HTTP/2 or HTTP/3), instead of the exit 97 refusal BL-6460 put in place.

## Context

BL-6460 (EXT-153) stopped these UDP-based extended protocols from bypassing `-x` / `ALL_PROXY`: coap, coaps, webtransport and `--dns-transport quic` now fail with exit 97 ("... cannot go through the proxy ...: ... reaches a proxy only through --masque"), and a default UDP `dns://` query goes over TCP through a CONNECT tunnel. ADR-1546 records that as the interim decision; the standing rule is a complete reimplementation, so the proxy should carry the datagrams.

Where to start: the `--masque` extension (`Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary`, ADR-1153) already has a CONNECT-UDP datagram connector (`MasqueDatagramConnector`, `ConnectUdpChannel`) built from a URI template, and the three handlers already let any `IProxyDatagramConnector` through. An extension may not reference another extension (`VerifyExtensionIsolation`), so the likely route is for the host or `Curl.Extension.Composition` to hand these handlers an `IProxyDatagramConnector` built from the selected HTTP proxy with RFC 9298's default template (`https://proxy:port/.well-known/masque/udp/{target_host}/{target_port}/`) when `-x` names an HTTP or HTTPS proxy. `tftp://` (`TftpMasqueRequest.cs`) shows the HTTP/1.1 request curl 8.23.0 sends for its own CONNECT-UDP attempt. Test against RFC 9298 and the extensions' ADRs, not against real curl (ADR-0999).

## Acceptance criteria

- [x] With a capture listener as `-x http://127.0.0.1:<port>` (and as `ALL_PROXY`), `coap://`, `coaps://`, `dns://` (default UDP and `--dns-transport quic`) and `webtransport://` each send a CONNECT-UDP request (RFC 9298) to the listener and no datagram to the target.
- [x] Against a proxy that grants the tunnel (an in-process stand-in), a `coap://` GET and a UDP `dns://` query complete through it with exit 0.
- [x] A SOCKS `-x` proxy keeps BL-6460's exit 97 refusal until BL-6469 lands; ADR-1546 is updated (or superseded) to say what now goes through the proxy.
- [x] A focused unit test in each changed library's own `.UnitTests` project pins the routing, platform-neutral, and the four quality gates hold.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: BL-6460 left the three handlers with only curl's direct datagram connector or `--masque`'s; nothing could open a
  CONNECT-UDP tunnel through `-x`, so they refused (exit 97) or, for UDP DNS, fell back to TCP.
- Route chosen (ADR-1546 amendment): not the `--masque` extension's client (an extended protocol may not reference an
  extension, and it takes a URI template, not `-x`) but curl's own CONNECT-UDP code that already carries `--http3`
  through an HTTP proxy (BL-942). `IConnector.OpenUdpTunnelAsync` (new default method, exit 7 when unsupported) is
  implemented by `TcpConnector` (shares `OpenUdpTunnelWithinConnectLimitAsync` with the QUIC path, so proxy TLS options,
  `Proxy-Authorization`, `-v` lines and `--connect-timeout` match) and forwarded by `PoolingConnector`,
  `EndPointRecordingConnector`, `PrerequestConnector`, `SocketCallbackConnector` and `CertificateCheckingConnector`.
  `ProxyDatagramRoute.ConnectorFor` + `HttpProxyUdpTunnelConnector` (Curl.Protocol.Abstractions) pick the tunnel for an
  HTTP/HTTP1.0/HTTPS proxy; the handlers take `services.Connector` for it. `Extended/Composition` needed no change (the
  extensions' own `CreateHandler` pass the connector), so `touches` widened in practice to Protocols/Abstractions,
  Transfer/Networking, Transfer/Engine, Extended/Abstractions and the three extension test projects.
- Not forwarded: WireGuard, SSH-jump, named-pipe and VM-socket extension connectors (an HTTP proxy through them gives exit
  7 `CONNECT-UDP is not available on this connector`).
- Measured with the built `curl.exe` and `ALL_PROXY=http://127.0.0.1:<port>` naming a PowerShell listener answering 403:
  coap, coaps, dns (UDP and `--dns-transport quic`) and webtransport each sent
  `GET http://127.0.0.1:<proxy>/.well-known/masque/udp/127.0.0.1/<port>/ HTTP/1.1`, exited 7
  `CONNECT-UDP tunnel failed, response 403`, and no datagram reached a UDP socket on the target port. `-x socks5://`
  still exits 97 for all four. `Hosts/Curl/Curl.Console.IntegrationTests/CurlUdpProxyTunnelIntegrationTests.cs` pins the
  same through `-x` in process, plus a coap GET and UDP dns query through a granting stand-in proxy (exit 0); 7 passed.
- Tested against RFC 9298 / RFC 9297 and the ADRs only, not real curl (extensions, ADR-0999). Not verified: an HTTPS
  proxy end to end, and Linux/macOS (CI will).
- Gates: `Measure-CodeQuality.ps1 -Library` over the seven changed libraries ran every test project reaching them; all
  green after updating `CurlCompositionTests` (coap now takes the pooling connector, 32 connecting handlers) and 100%
  line and branch with no member over a gate after one more SOCKS `tcp` routing test in DnsQuery.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 8c0ffb6f 8467a799 a90c6646 ff8eb9ba efc6e1b7.
- 2026-12-05: Doing -> Done. coap, coaps, dns (UDP and QUIC) and webtransport now send their datagrams through an HTTP or HTTPS -x/ALL_PROXY proxy in a CONNECT-UDP tunnel; SOCKS still exits 97
