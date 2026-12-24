---
id: BL-7325
title: End an upload whose TLS write is held up when an alert, a bad record or a response after a HelloRequest arrives
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientStream.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls12RecordLayer.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7325 — End an upload whose TLS write is held up when an alert, a bad record or a response after a HelloRequest arrives

## Goal

An upload whose TLS write is held up, because the server has stopped reading, ends when the server's alert, a bad record or a response after a
HelloRequest arrives, as curl 8.24.0's does.

## Context

Measured on 2026-12-24 by session lane 6 on Linux, over loopback: `curl -sS -k --tls-max 1.2 -m 12 -T <64 MB file> https://127.0.0.1:<port>/` against a
throwaway TLS 1.2 server that reads the request head, reads nothing more, waits 1.5 s, sends the bytes below and keeps the connection open.
curl 8.24.0 is `i81b4u/byo-curl:8.24.0-2026121601` (OpenSSL 4.1.1); Curl is the build at 7f86bdd64f.

| The server sends | curl 8.24.0 | Curl |
| --- | --- | --- |
| a fatal `internal_error` alert | exit 56 in 1 s, `OpenSSL SSL_read: ... tlsv1 alert internal error` | exit 28 when `-m` ends it |
| a record that does not decrypt | exit 56 in 2 s | exit 28 when `-m` ends it |
| a HelloRequest, then a 413 response | exit 0 with the 413's body in 2 s | exit 28 when `-m` ends it |
| a 413 response alone | exit 0 with the 413's body in 2 s | the same |

Without `-m` Curl waits for as long as the server keeps the connection open.

Read in the code, not proved: `Tls12ClientStream.RenegotiateAsync` waits for `writesAllowed`, and `Tls12RecordLayer.SendAlertAsync` for `writeLock`, which the held
write keeps. The server's own alert needs neither, so there the read has probably failed and the HTTP upload goes on waiting for its write
(`HttpRequestBodyWriter`). TLS 1.3, HTTP/2 uploads and other protocols were not measured.

## Acceptance criteria

- [ ] Curl ends as curl 8.24.0 does, with its exit code and message, in the first three rows above.
- [ ] The first two rows are measured over TLS 1.3 too, and Curl does what curl does there.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: ad28c05b dcd7c151 47f88e4b c271975f.
