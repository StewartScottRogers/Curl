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
completed:
---
# BL-7635 — Say server response timeout when --connect-timeout ends a proxied FTP data connection's CONNECT, as curl does

## Goal

When `--connect-timeout` ends an `ftp -p` transfer while the proxy's reply to the data connection's CONNECT stalls, stderr is curl 8.24.0's.

## Context

Measured in BL-7634 (Windows only, loopback proxy, `-p -x`, `--connect-timeout 1 -m 10`, data CONNECT answered by nothing or by `HTTP/1.1 200 OK` and one CRLF): curl 8.24.0 says `curl: (28) server response timeout`, Curl `curl: (28) Connection timeout after N ms`. Exit 28, `%{http_code}` 000 and the counts match. Not measured: Linux, the `-v` lines, SOCKS, a direct dial (ADR-1738 chose Curl's message).

## Acceptance criteria

- [ ] stderr and `-v` output match curl 8.24.0 for a stalled data CONNECT ended by `--connect-timeout`, pinned by a unit test.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: f795d437 c271975f efc6e1b7.
