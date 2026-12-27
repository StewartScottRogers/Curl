---
id: BL-7215
title: Write curl 8.24.0 -v lines Curl still misses on FTP range and TLS failures
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7215 — Write curl 8.24.0 -v lines Curl still misses on FTP range and TLS failures

## Goal

Curl's `-v` output for the FTP cases below equals curl 8.24.0's.

## Context

Measured 2026-12-23 while doing BL-7052 (`Record-CurlExchange.ps1 -Ftp`, curl 8.24.0 official Windows build). Curl
lacks: `* Excess found writing body: excess = 21, size = -1, maxdownload = 5, bytecount = 5` for `-r 0-4` when
`SIZE` answers 500 and the file is longer than the range; `* closing connection #0` when the TLS handshake after
`AUTH` fails (`AUTH=334`, exit 35); `* [FTP] connected` under `--trace-config ftp`. Without `-s`, a missing file
(`SIZE` and `RETR` 550) draws two progress meter rows in curl and one in Curl.

## Acceptance criteria

- [ ] Each case above is re-measured with curl 8.24.0 and Curl writes the same lines, pinned by a unit test each.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 9f15d717 c271975f efc6e1b7.
