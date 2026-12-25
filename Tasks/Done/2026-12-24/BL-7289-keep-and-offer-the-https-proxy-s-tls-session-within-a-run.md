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
completed: 2026-12-24
---
# BL-7289 — Keep and offer the HTTPS proxy's TLS session within a run

## Goal

A second connection to an HTTPS proxy in one run offers the TLS session the first one received from the proxy, as curl 8.24.0 does.

## Context

Read in BL-7247, not measured: curl 8.24.0's session cache also holds sessions of an HTTPS proxy, keyed by the proxy and the `--proxy-*` settings. `EngineComposition.Transports.cs` (`CreateTlsProvider`) gives the HTTPS proxy's provider no `TlsSessionCache`, so each handshake with it is a full one. `TcpConnector` already names the proxy as the handshake's `TlsSessionPeer` (scheme `https-proxy`, ADR-1877), so its sessions can never mix with an origin's.

## Acceptance criteria

- [x] Whether curl 8.24.0 resumes with an HTTPS proxy is measured, and Curl does the same.
- [x] `--proxy-insecure`, `--proxy-cacert`, `--proxy-cert` or `--proxy-pinnedpubkey` added, removed or changed makes a full handshake.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Cause as read: `EngineComposition.CreateTransports` gave the HTTPS proxy's TLS provider no session cache. It now shares the run's (ADR-1916).
- Measured on 2026-12-24 on Linux beside curl 8.24.0, with `openssl s_server -www` as the proxy: 18 cases over TLS 1.2 and again over TLS 1.3, the same exit code and
  `New` or `Reused` in 17. The other: curl makes a full handshake with the proxy when the origin's `-k` or `--cacert` changes, and Curl resumes. Those decide
  nothing about the proxy, so Curl leaves them out (ADR-1916).
- A `--ssl-sessions` file now holds the proxy's TLS 1.3 sessions. The reference curl has no such option, so what curl writes for a proxy is not known.
- The `-v` lines of any resumed handshake still differ from curl's; added to BL-7319.
- Done in 7aaaf21252, waiting on CI. `Measure-CodeQuality.ps1` on `Curl.Engine.UnitLibrary`: 0 failing members. Engine tests: 3717 passed on Windows, 3707 on Linux.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: eea522a7 e204ad0c 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. CI run 51611720614 passed
