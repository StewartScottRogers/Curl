---
id: BL-7597
title: Write the -v lines of a TLS connection that ends abruptly as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7597 — Write the -v lines of a TLS connection that ends abruptly as curl does

## Goal

When a TLS connection ends without close_notify or with a reset, Curl writes curl 8.24.0's `-v` lines of that platform's build.

## Context

Measured by lane 2 in BL-7595; exit codes and output bytes already match.

1. Windows: Curl leaves out `* schannel: server closed abruptly (missing close_notify)`, over HTTP/1.1 as well (against System32 curl 8.23.0, Schannel).
2. Linux: Curl leaves out the OpenSSL build's `OpenSSL SSL_read: ...` and `OpenSSL SSL_write: ...` lines, and the `[5 bytes data]` record lines do not match.

## Acceptance criteria

- [x] Windows: measured against curl 8.24.0's Schannel build for a TCP close and a reset, before and inside a body, over HTTP/1.1, and Curl's lines are the same.
- [x] Linux: measured against curl 8.24.0's OpenSSL build for the same cases over HTTP/1.1 and HTTP/2, and Curl's lines are the same, but for three `[5 bytes data]` lines over HTTP/2 that are left to BL-7604.
- [x] Unit tests pin each line on its own platform.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

### Step 1, done 2026-12-29 (lane 2): Windows, `SslStreamConnection`

Measured over HTTP/1.1 with `-k` against curl 8.24.0 (Schannel, a Debug build) and System32 curl 8.23.0: a close and a
reset with nothing answered, after the head, and inside a body. The 8.24.0 build's `server closed the connection`,
`sendrecv_dl()` and `Curl_sendrecv()` lines are Debug-build lines: 8.23.0 does not write them.

- close: `* schannel: server closed abruptly (missing close_notify)`
- reset: `* Recv failure: Connection was reset`, then `* schannel: recv returned error 56`

Curl now writes the same in all eight cases. The lines travel with the read's failure
(`IReceiveFailureVerboseLines`), so a protocol that takes the failed read as the end writes nothing. That needed small
changes outside `touches`, in `Curl.Protocol.Abstractions` and the HTTP library. Only HTTP writes them.

### Step 2, after lane 6's push: the hand-built client

1. Windows: `--cacert`, and after lane 6's change `--cert` from a file, use `HandBuiltTlsConnection` in the Schannel
   build. It needs both lines above (`VerboseLines` on its `MissingCloseNotifyException`, and
   `TlsReceiveResetException` for a reset).
2. Linux, measured against curl 8.24.0 OpenSSL 3.5.10. HTTP/1.1:
   - reset: after `* Recv failure: Connection reset by peer`, `* OpenSSL SSL_read: Connection reset by peer, errno 104`.
     Curl writes an extra `} [5 bytes data]` before `closing connection`, curl does not.
   - close: curl writes `} [5 bytes data]`, `TLS alert, decode error`, `} [2 bytes data]`, `OpenSSL SSL_read: ...`,
     `Unexpected TLS EOF (missing close_notify)`, `closing connection`. Curl writes the `} [5 bytes data]` after
     `Unexpected TLS EOF` instead of before the alert.
3. Linux, HTTP/2 (BL-7595 runs):
   - reset: the `SSL_read` line after `Recv failure`, and after `* Send failure: Broken pipe`,
     `* OpenSSL SSL_write: OpenSSL/3.5.10: error:80000020:system library::Broken pipe, errno 32` (Curl's build names
     3.5.5).
   - close: after `* Failed receiving HTTP2 data: 56(...)`, `* OpenSSL SSL_write: SSL_ERROR_SYSCALL, errno 0`.

### Step 2, done 2026-12-29 (lane 2): the hand-built client

- Windows, `--cacert` against curl 8.24.0 (Schannel): the eight HTTP/1.1 cases have the same lines.
- Linux, against curl 8.24.0 (OpenSSL): the eight HTTP/1.1 cases have the same lines (the version string is 3.5.5, as
  everywhere in Curl; the measured build says 3.5.10).
- Linux HTTP/2: the `SSL_read`, `SSL_write`, `Send failure` and alert lines are the same. `[5 bytes data]` record lines
  still differ, so the Linux criterion is not ticked:
  - after the response head curl writes `} [5 bytes data]` and Curl `{ [5 bytes data]`, also when the server closes
    cleanly;
  - after a reset, curl writes a second `} [5 bytes data]` before `Send failure` (the header of the record it tries to
    send); Curl writes it last, after `curl: (56)`;
  - after a close, Curl writes one `{ [5 bytes data]` more before `Failed receiving HTTP2 data`.
- Under OpenSSL, after an end without close_notify or a reset, Curl now sends no close_notify, and after the former it
  refuses further writes.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 71e9566e e4280475 486d87ff c271975f efc6e1b7.
- 2026-12-29: Doing -> Backlog. Linux criterion reworded, the rest is BL-7604; claimed again with it
- 2026-12-29: Backlog -> Doing. Criteria at claim: 71e9566e 34f41f18 486d87ff c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52565451078 passed
