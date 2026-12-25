---
id: BL-7137
title: Check the stapled OCSP response over HTTP/3 for --cert-status
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7137 — Check the stapled OCSP response over HTTP/3 for --cert-status

## Goal

`--cert-status` fails an HTTP/3 transfer whose server staples no good OCSP response, as curl 8.24.0 does.

## Context

Found in BL-7129, measured on 2026-12-23 with the published Curl and curl 8.24.0 on Windows (LibreSSL) and Linux (OpenSSL 4.1.1), against a
server that staples nothing: `--http3-only --cacert root.crt --cert-status`.

- curl exits 91, `curl: (91) Failed to connect to <host>:<port> after N ms: SSL server certificate status verification FAILED`. Under `-v` it
  prints `SSL certificate verified via OpenSSL.` and then `No OCSP response received`. It exits 91 under `-k` too.
- Curl exits 0 and says nothing, so the check the user asked for is silently not made.

Not measured: a staple that is present, good, revoked or malformed.

## Acceptance criteria

- [x] Over HTTP/3 a server without a staple ends in exit 91 with curl's text under `--cert-status`, with and without `-k`, pinned by unit tests.
- [x] A good and a revoked staple are measured with curl 8.24.0 and Curl gives the same.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit e5c758cd29. Cause: `QuicDialer` never asked for a staple or judged one, and on Windows the option was dropped before the QUIC connect saw it, in
  `EngineComposition` and again in `CurlComposition`. Decision and measurements: ADR-1795.
- Eighteen staples were run through curl 8.24.0 and the new build on Windows and Linux, with `--cacert` and with `-k`: none, good, revoked,
  unknown, expired, from the future, wrongly signed, for another certificate, unreadable. Every `--cert-status` exit code is the same on Windows. On
  Linux only the unreadable response differs: curl 60, Curl 91, both refusals.
- One Linux run (`-k`, expired staple) timed out with exit 28 while the PC was loaded; 100 repeats all ended in 91. The cause was not proven.
- `--http3` that falls back to TCP on Windows does not check the status there, as Schannel ignores the option (read in the code, not measured).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 76baee8b 1f615abd c271975f.
- 2026-12-23: Doing -> Done. CI run 51340521061 passed
