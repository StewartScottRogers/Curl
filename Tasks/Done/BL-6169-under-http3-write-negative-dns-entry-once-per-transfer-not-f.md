---
id: BL-6169
title: Under --http3 write Negative DNS entry once per transfer, not for both the QUIC and TCP attempts
priority: Low
assignee: Claude
pipeline: direct
depends-on: [BL-6161]
touches: [Curl.Networking.UnitLibrary/TcpConnector.Multiplexed.cs, Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs, Curl.Networking.UnitLibrary/TcpConnector.ResolveFailure.cs, Curl.Networking.UnitTests/TcpConnectorQuicTests.NegativeDnsEntry.cs]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6169 — Under --http3 write Negative DNS entry once per transfer, not for both the QUIC and TCP attempts

## Goal

Under `--http3` a transfer answered from a negative DNS cache entry writes `Negative DNS entry` once.

## Context

Found by BL-6161: `curl -s -v --http3 https://t.invalid/ https://t.invalid/` through Curl writes `Negative DNS entry` twice before the second transfer's `Could not resolve host:` lines, once from the QUIC attempt's resolve (`TcpConnector.Multiplexed.cs`) and once from the TCP attempt's. curl.se's 8.18.0 ngtcp2 build writes it once (measured by BL-6161, ADR-1516). `QuicResolveFailureEvents` already silences the other failure lines of the QUIC attempt.

## Acceptance criteria

- [x] A test pins one `Negative DNS entry` line for the two attempts of an `--http3` transfer to a cached unresolved name, and that `--http3-only` still writes it.

## Notes

- `ResolveNotingCacheAsync` now takes where `Negative DNS entry` goes; the QUIC resolve passes
  `QuicResolveFailureEvents`, so the line follows the other failure lines: silent when a TCP attempt takes
  part in the transfer. No new ADR: ADR-1516 already decides that those lines are written once, by the TCP attempt.
- The CONNECT-UDP proxy resolve (`ResolveProxyAsync`) had the same duplicate through an unresolved proxy, so it
  passes its failure events too. That needed `TcpConnector.ResolveFailure.cs`, added to `touches`; no task in
  Doing on `origin/work/dark-factory` names it.
- Tests: `TcpConnectorQuicTests.NegativeDnsEntry.cs` (direct `--http3` and `--http3-only`, and both through an
  HTTP proxy). Networking fast tests green (5157 passed); `Measure-CodeQuality.ps1` for the library: 0 failing members.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 2cedb3b8.
- 2026-11-29: Doing -> Done. Under --http3 a negative DNS cache entry writes Negative DNS entry once, from the TCP attempt; --http3-only still writes it.
