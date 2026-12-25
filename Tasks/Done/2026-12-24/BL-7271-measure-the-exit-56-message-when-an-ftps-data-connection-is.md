---
id: BL-7271
title: Measure the exit 56 message when an FTPS data connection is dropped without close_notify
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7271 — Measure the exit 56 message when an FTPS data connection is dropped without close_notify

## Goal

A dropped FTPS data connection prints what the platform's curl prints.

## Context

Found in BL-7253. Measured: the server sent a 14-byte file over `PROT P`, never sent `close_notify` and dropped both connections after 5 s
(`Record-CurlExchange.ps1 -Ftp -FtpDataKeepOpen`, `--ssl-reqd -k`). Both exit 56. curl 8.24.0 (LibreSSL) prints `curl: (56) Connection closed
abruptly`; Curl prints `curl: (56) Failure when receiving data from the peer`. Not measured: the Windows Schannel curl or the OpenSSL build.

## Acceptance criteria

- [x] Notes state what the Schannel and OpenSSL curl print here, measured, and Curl prints the same per platform, pinned by a test.

## Notes

Measured 2026-12-24 with `Record-CurlExchange.ps1 -Ftp -FtpDataKeepOpen`, `-sS --ssl-reqd -k`, on loopback. "No SIZE" means the server refuses `SIZE`.

| curl | with SIZE | no SIZE |
| --- | --- | --- |
| 8.24.0, OpenSSL 3.5.10 (Linux) | 56 `Unexpected TLS EOF (missing close_notify)` | the same |
| 8.24.0, LibreSSL (Windows) | 56 `Connection closed abruptly` | the same |
| 8.23.0, Schannel (Windows) | 0, no message | 56 `schannel: server closed abruptly (missing close_notify)` |
| 8.23.0, OpenSSL 4.1.1 (Linux, a third-party image) | 28 `Timeout was reached` | 56 `OpenSSL SSL_read: ... unexpected eof while reading, errno 0` |

- No Schannel build of 8.24.0 was at hand. Neither 8.23.0 build reports the missing close_notify when SIZE gave the length and both 8.24.0 builds do,
  so the Schannel exit 0 is taken for the older version's behaviour, an inference, and Curl keeps 56 there.
- Curl now prints the TLS layer's own message: the Schannel text on Windows and the OpenSSL text on Linux and macOS, as its other TLS messages do.
  The built Curl was compared after the last code change: on Linux all four lines are the same as curl 8.24.0's; on Windows the text is that of the Schannel build.
- A data connection that is reset instead: curl 8.24.0 with OpenSSL ends with 56 `Recv failure: Connection reset by peer`, the LibreSSL and Schannel builds with 0. Curl on Windows gives 0.
- Pinned by `TlsDataConnectionDroppedTests`.
- Gate on 2026-12-24: `Curl.Original.Protocol.Ftp` 0 failing members. Ftp tests: 1524 passed on Windows and on Linux.
- Other protocols over TLS were not measured: BL-7344.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 7a80f150.
- 2026-12-24: Doing -> Done. CI run 51662325923 passed
