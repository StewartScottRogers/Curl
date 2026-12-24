---
id: BL-7334
title: End every -Z transfer at once when DATA comes before a head on a shared HTTP/2 TLS connection
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-24
completed:
---
# BL-7334 — End every -Z transfer at once when DATA comes before a head on a shared HTTP/2 TLS connection

## Goal

Curl ends every transfer of a -Z run at once, with curl's messages, when the server sends DATA on a stream before its head over TLS.

## Context

Seen by session lane 2 on 2026-12-24 during BL-7236; the build before BL-7236 did the same. Five `-T` uploads of 1000 bytes with `-Z -k --http2` share one connection; the server sends DATA on stream 3 (`Record-CurlExchange.ps1 -Http2Origin alpn -Tls -Http2Frames 'B 00000100010000000361' -RespondAfterBodyBytes 5000`). curl 8.24.0: exit 16 five times at once. Curl: one exit 56 `schannel: server closed abruptly (missing close_notify)`, at most one or two exit 16, the rest exit 28 after `-m`. Over h2c Curl matches curl.

## Acceptance criteria

- [ ] The command line above gives curl 8.24.0's exit codes and messages, without waiting for `-m`.
- [ ] A focused unit test in the library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: ecefb6b1 76295156 c271975f.
