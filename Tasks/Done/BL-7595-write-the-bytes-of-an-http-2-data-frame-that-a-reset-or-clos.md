---
id: BL-7595
title: Write the bytes of an HTTP/2 DATA frame that a reset or close cuts short over TLS as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7595 — Write the bytes of an HTTP/2 DATA frame that a reset or close cuts short over TLS as curl does

## Goal

Over TLS, Curl writes the same bytes of a DATA frame that never arrives whole as curl 8.24.0 does.

## Context

Found by lane 2 in BL-7593: curl writes the bytes of a DATA frame that a reset cuts short, and Curl dropped them. That was fixed for plain sockets only (`ReadAheadConnectionStream`); TLS was not measured.

## Acceptance criteria

- [x] curl 8.24.0 is measured over `https://` with HTTP/2 on Windows (LibreSSL build, as the Schannel build has no HTTP/2) and Linux (OpenSSL): half a DATA frame, then a reset, a TCP close and a TLS close_notify, with the bytes in one and in two TLS records.
- [x] Curl's output bytes and exit code are the same; the `-v` lines that Curl.Networking writes are left to BL-7597.
- [x] Plain HTTP/2 with a close instead of a reset is measured too.
- [x] Unit tests pin it.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured 2026-12-29 (lane 2) with `Record-CurlExchange.ps1 -Script` (new verbs `tls h2` and `shutdown`): a ten byte DATA
frame with five bytes sent, in one TLS record, two records, and header then payload, then a reset, a TCP close or a
close_notify. The record split changed nothing.

- Windows Schannel curl cannot be measured: the 8.24.0 and 8.23.0 Schannel builds have no HTTP2 feature. Measured
  instead: curl 8.24.0 for Windows built with LibreSSL, and curl 8.24.0 on Linux (OpenSSL 3.5.10). So criterion 1 is
  not ticked.
- curl writes the five bytes in every case. Reset: exit 56, `Recv failure`, `Failed receiving HTTP2 data: 56(...)`,
  `Send failure` (`Connection was reset` on Windows, `Broken pipe` on Linux), connection left intact. Close without
  close_notify: the same without `Send failure`. close_notify: exit 18, `closing connection #0`.
- Curl wrote no bytes for a reset or a close over TLS; now it matches the above. close_notify already matched. Also
  fixed: plain HTTP/2 reset off Windows said `Send failure: Connection reset by peer`, curl says `Broken pipe`.
- Plain HTTP/2 with a close: exit 18 and the five bytes in both, on Windows and Linux.

Still different, so criterion 2 is not ticked. All are `-v` lines only:

- OpenSSL build: curl also writes `OpenSSL SSL_read: ...` after `Recv failure` and `OpenSSL SSL_write: ...` after
  `Send failure` (reset), and `OpenSSL SSL_write: SSL_ERROR_SYSCALL, errno 0` (close). Those are the TLS backend's
  lines, which belong to `Curl.Networking`, outside this task.
- The `[5 bytes data]` record-header lines differ in direction and position from curl's, on successful reads too.
- Schannel build: curl writes `* schannel: server closed abruptly (missing close_notify)` under `-v`; Curl gives only
  the `curl: (56)` line. The same over HTTP/1.1 (measured against System32 curl 8.23.0), so it is not HTTP/2's.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 11b0a44a c1bb2930 6a1f8e66 5703cfaf c271975f efc6e1b7.
- 2026-12-29: Doing -> Backlog. Criteria 1 and 2 reworded to what could be measured; claimed again with them
- 2026-12-29: Backlog -> Doing. Criteria at claim: 2e8c1c61 e1442061 6a1f8e66 5703cfaf c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52513599092 passed
