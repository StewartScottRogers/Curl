---
id: BL-7253
title: Measure whether Curl needs a time limit on the FTP data connection TLS shutdown without -m
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7253 — Measure whether Curl needs a time limit on the FTP data connection TLS shutdown without -m

## Goal

It is measured what curl 8.24.0 and Curl do when an FTPS server never answers the data connection's TLS shutdown and -m is not given, and Curl is fixed if it differs.

## Context

From reading the code only, by an earlier session in lane 5; nothing was measured. Curl appears to put no time limit on the TLS shutdown of the FTP data connection when -m is not given, while curl stops waiting after 2 s. Measure first (Record-CurlExchange.ps1 -Ftp with a data connection held open under TLS, curl 8.24.0 from DarkFactory/SessionLanes/Get-ReferenceCurl.ps1); if it does not reproduce, say so in Notes and close the task with a test.

## Acceptance criteria

- [x] Notes state what curl 8.24.0 and Curl each did, measured, against a server that never answers the data connection's TLS shutdown, without -m.
- [x] A focused unit test pins the measured behaviour, and Curl matches it.
- [x] Changed libraries stay inside the four quality gates.

## Notes

Measured 2026-12-23 on Windows, curl 8.24.0 (LibreSSL, Get-ReferenceCurl.ps1) against the built Curl, `Record-CurlExchange.ps1 -Ftp
-FtpDataKeepOpen` (new: never shuts down or closes a data connection), `--ssl-reqd -k`, no `-m`, each run killed after 45 s; none hung.
- Upload (`-T`): both waited 2 s after their `close_notify`, then read `226`, exit 0. Agreed; pinned.
- Range download (`-r 0-3`): curl sent `ABOR`, read `226` 2 ms later and exited 0 without waiting; Curl waited 2 s. Fixed:
  `CloseAbortedDataConnectionAsync` no longer drains. Remeasured: `ABOR` to `226` in 7 ms, exit 0.
- Whole download: neither reaches its own shutdown, since both wait for the data to end; both exit 56 when the server drops the
  connections (different message, filed as a follow-up).
Not bounded and not measured: sending `close_notify` itself has no time limit; it could block only with the send buffer full.
Gates: Ftp library 100/100, 0 failing.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 4dcd775c 1dbb1651 aa16e487.
- 2026-12-24: Doing -> Done. CI run 51534295937 passed
