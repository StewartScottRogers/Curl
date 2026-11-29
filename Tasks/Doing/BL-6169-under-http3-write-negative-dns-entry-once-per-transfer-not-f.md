---
id: BL-6169
title: Under --http3 write Negative DNS entry once per transfer, not for both the QUIC and TCP attempts
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6161]
touches: [Curl.Networking.UnitLibrary/TcpConnector.Multiplexed.cs, Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs, Curl.Networking.UnitTests/TcpConnectorQuicTests.NegativeDnsEntry.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6169 — Under --http3 write Negative DNS entry once per transfer, not for both the QUIC and TCP attempts

## Goal

Under `--http3` a transfer answered from a negative DNS cache entry writes `Negative DNS entry` once.

## Context

Found by BL-6161: `curl -s -v --http3 https://t.invalid/ https://t.invalid/` through Curl writes `Negative DNS entry` twice before the second transfer's `Could not resolve host:` lines, once from the QUIC attempt's resolve (`TcpConnector.Multiplexed.cs`) and once from the TCP attempt's. curl.se's 8.18.0 ngtcp2 build writes it once (measured by BL-6161, ADR-1516). `QuicResolveFailureEvents` already silences the other failure lines of the QUIC attempt.

## Acceptance criteria

- [ ] A test pins one `Negative DNS entry` line for the two attempts of an `--http3` transfer to a cached unresolved name, and that `--http3-only` still writes it.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 2cedb3b8.
