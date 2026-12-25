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
completed: 2026-12-24
---
# BL-7334 — End every -Z transfer at once when DATA comes before a head on a shared HTTP/2 TLS connection

## Goal

Curl ends every transfer of a -Z run at once, with curl's messages, when the server sends DATA on a stream before its head over TLS.

## Context

Seen by session lane 2 on 2026-12-24 during BL-7236; the build before BL-7236 did the same. Five `-T` uploads of 1000 bytes with `-Z -k --http2` share one connection; the server sends DATA on stream 3 (`Record-CurlExchange.ps1 -Http2Origin alpn -Tls -Http2Frames 'B 00000100010000000361' -RespondAfterBodyBytes 5000`). curl 8.24.0: exit 16 five times at once. Curl: one exit 56 `schannel: server closed abruptly (missing close_notify)`, at most one or two exit 16, the rest exit 28 after `-m`. Over h2c Curl matches curl.

## Acceptance criteria

- [x] The command line above gives curl 8.24.0's exit codes and messages, without waiting for `-m`.
- [x] A focused unit test in the library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-24 (session lane 5). Reproduced on Windows: curl 8.24.0 gives exit 16 five times at once (one `nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`, four `Error in the HTTP2 framing layer`); Curl gave one framing 16, one 56 `schannel: server closed abruptly`, three 28 after `-m`.
- Cause: the stream the DATA names fails the connection from its own read, after the other streams had begun waiting for the next bytes. The server sends none, so they waited; over TLS it then closed on the GOAWAY without close_notify, which one took as its own failure. Over h2c the close is a clean end, so it matched.
- Fix (`Http2Session`, no ADR needed): shutting the connection down completes a signal every waiting stream also waits for, and a read that fails after it is not the transfer's failure. `Http2DataBeforeHeadSharedConnectionTests` fails on the old code (30 s wait) and passes now.
- Built Curl after the last code change, three runs over TLS and one over h2c: the same five exit codes and messages as curl 8.24.0.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: ecefb6b1 76295156 c271975f.
- 2026-12-24: Doing -> Done. CI run 51670225677 passed
