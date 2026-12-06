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
completed:
---
# BL-6468 — Route coap, coaps, dns over UDP and QUIC, and webtransport through an HTTP -x proxy with CONNECT-UDP (RFC 9298) instead of refusing them

## Goal

`curl -x http://proxy:port coap://host/`, `coaps://`, `dns://` (default UDP and `--dns-transport quic`) and `webtransport://` send their datagrams through the HTTP or HTTPS proxy as a CONNECT-UDP tunnel (RFC 9298: `GET /.well-known/masque/udp/<host>/<port>/` with `Upgrade: connect-udp`, or extended CONNECT over HTTP/2 or HTTP/3), instead of the exit 97 refusal BL-6460 put in place.

## Context

BL-6460 (EXT-153) stopped these UDP-based extended protocols from bypassing `-x` / `ALL_PROXY`: coap, coaps, webtransport and `--dns-transport quic` now fail with exit 97 ("... cannot go through the proxy ...: ... reaches a proxy only through --masque"), and a default UDP `dns://` query goes over TCP through a CONNECT tunnel. ADR-1546 records that as the interim decision; the standing rule is a complete reimplementation, so the proxy should carry the datagrams.

Where to start: the `--masque` extension (`Extended/Features/Masque/Curl.Extension.Masque.UnitLibrary`, ADR-1153) already has a CONNECT-UDP datagram connector (`MasqueDatagramConnector`, `ConnectUdpChannel`) built from a URI template, and the three handlers already let any `IProxyDatagramConnector` through. An extension may not reference another extension (`VerifyExtensionIsolation`), so the likely route is for the host or `Curl.Extension.Composition` to hand these handlers an `IProxyDatagramConnector` built from the selected HTTP proxy with RFC 9298's default template (`https://proxy:port/.well-known/masque/udp/{target_host}/{target_port}/`) when `-x` names an HTTP or HTTPS proxy. `tftp://` (`TftpMasqueRequest.cs`) shows the HTTP/1.1 request curl 8.23.0 sends for its own CONNECT-UDP attempt. Test against RFC 9298 and the extensions' ADRs, not against real curl (ADR-0999).

## Acceptance criteria

- [ ] With a capture listener as `-x http://127.0.0.1:<port>` (and as `ALL_PROXY`), `coap://`, `coaps://`, `dns://` (default UDP and `--dns-transport quic`) and `webtransport://` each send a CONNECT-UDP request (RFC 9298) to the listener and no datagram to the target.
- [ ] Against a proxy that grants the tunnel (an in-process stand-in), a `coap://` GET and a UDP `dns://` query complete through it with exit 0.
- [ ] A SOCKS `-x` proxy keeps BL-6460's exit 97 refusal until BL-6469 lands; ADR-1546 is updated (or superseded) to say what now goes through the proxy.
- [ ] A focused unit test in each changed library's own `.UnitTests` project pins the routing, platform-neutral, and the four quality gates hold.
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 8c0ffb6f 8467a799 a90c6646 ff8eb9ba efc6e1b7.
