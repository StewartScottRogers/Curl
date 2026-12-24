---
id: BL-7289
title: Keep and offer the HTTPS proxy's TLS session within a run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Transports.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7289 — Keep and offer the HTTPS proxy's TLS session within a run

## Goal

A second connection to an HTTPS proxy in one run offers the TLS session the first one received from the proxy, as curl 8.24.0 does.

## Context

Read in BL-7247, not measured: curl 8.24.0's session cache also holds sessions of an HTTPS proxy, keyed by the proxy and the `--proxy-*` settings. `EngineComposition.Transports.cs` (`CreateTlsProvider`) gives the HTTPS proxy's provider no `TlsSessionCache`, so each handshake with it is a full one. `TcpConnector` already names the proxy as the handshake's `TlsSessionPeer` (scheme `https-proxy`, ADR-1877), so its sessions can never mix with an origin's.

## Acceptance criteria

- [ ] Whether curl 8.24.0 resumes with an HTTPS proxy is measured, and Curl does the same.
- [ ] `--proxy-insecure`, `--proxy-cacert`, `--proxy-cert` or `--proxy-pinnedpubkey` added, removed or changed makes a full handshake.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: eea522a7 e204ad0c 47f88e4b c271975f.
