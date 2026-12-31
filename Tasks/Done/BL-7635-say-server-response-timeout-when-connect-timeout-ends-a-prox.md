---
id: BL-7635
title: Say server response timeout when --connect-timeout ends a proxied FTP data connection's CONNECT, as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7635 — Say server response timeout when --connect-timeout ends a proxied FTP data connection's CONNECT, as curl does

## Goal

When `--connect-timeout` ends an `ftp -p` transfer while the proxy's reply to the data connection's CONNECT stalls, stderr is curl 8.24.0's.

## Context

Measured in BL-7634 (Windows only, loopback proxy, `-p -x`, `--connect-timeout 1 -m 10`, data CONNECT answered by nothing or by `HTTP/1.1 200 OK` and one CRLF): curl 8.24.0 says `curl: (28) server response timeout`, Curl `curl: (28) Connection timeout after N ms`. Exit 28, `%{http_code}` 000 and the counts match. Not measured: Linux, the `-v` lines, SOCKS, a direct dial (ADR-1738 chose Curl's message).

## Acceptance criteria

- [x] stderr and `-v` output match curl 8.24.0 for a stalled data CONNECT ended by `--connect-timeout`, pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced against curl 8.24.0 (Windows, `-p -x`, data CONNECT answered by nothing, one line of a 200, or an unfinished 403). curl depends on how the data connection was asked for: after `EPSV` it says `Proxy CONNECT aborted due to timeout`, `Failed EPSV attempt. Disabling EPSV`, sends `PASV` and exits 28 `server response timeout`; under `--disable-epsv` it exits 28 `Proxy CONNECT aborted due to timeout`. Curl now does both.
- Cause: `FtpSession` handled the ended dial as a direct one. Fixed in `fix(ftp): BL-7635 ...`; ADR-1738 amended, ADR 2047 not used. Not measured: Linux, SOCKS, an HTTPS proxy.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: f795d437 c271975f efc6e1b7.
- 2026-12-30: Doing -> Done. CI run 52703436527 passed
