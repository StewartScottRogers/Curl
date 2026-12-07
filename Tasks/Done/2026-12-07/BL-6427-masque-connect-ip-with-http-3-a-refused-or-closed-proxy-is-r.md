---
id: BL-6427
title: --masque CONNECT-IP with HTTP/3: a refused or closed proxy is reported as exit 56 Connection refused, not exit 7
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/DatagramConnectorUdpChannelOpener.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.Multiplexed.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6427 — --masque CONNECT-IP with HTTP/3: a refused or closed proxy is reported as exit 56 Connection refused, not exit 7

## Goal

A CONNECT-IP tunnel through a proxy that refuses reports the proxy connector's own exit code and message, not exit 56.

## Context

Sibling of BL-6412 (CONNECT-UDP). `QuicDialer` now opens a connector channel through the connector before the handshake instead of lazily on the first send.

## Acceptance criteria

- [x] <!-- A statement someone else can check from the repository without asking a question. -->

## Notes

## Log

- 2026-12-05: Created.

## Notes

Follow-up of BL-6412 (EXT-151). A CONNECT-IP tunnel needs an address, so QUIC opens its channel lazily on the first send (`DatagramConnectorUdpChannelOpener.ConnectorDatagramChannel`), and a proxy refusal there becomes a `SocketException` (ConnectionRefused), reported as exit 56. Open the channel eagerly (or carry the connector's exit code and message) so it reads exit 7 with the proxy's message, as CONNECT-UDP now does.
- 2026-12-05: Backlog -> Doing. Criteria at claim: fbecace0.

- 2026-12-05: Fixed in QuicDialer.OpenChannelAsync: a DatagramConnectorUdpChannelOpener channel is opened before the handshake through the connector (OpenByNameAsync with the address), so a refusal is the connector exit code and message. Networking fast tests 5338 passed; quality 0 failing members.
- 2026-12-05: Doing -> Done. CONNECT-IP refusal reports the connector's exit code and message
