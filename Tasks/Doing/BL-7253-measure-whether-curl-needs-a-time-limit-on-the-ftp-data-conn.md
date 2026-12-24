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
completed:
---
# BL-7253 — Measure whether Curl needs a time limit on the FTP data connection TLS shutdown without -m

## Goal

It is measured what curl 8.24.0 and Curl do when an FTPS server never answers the data connection's TLS shutdown and -m is not given, and Curl is fixed if it differs.

## Context

From reading the code only, by an earlier session in lane 5; nothing was measured. Curl appears to put no time limit on the TLS shutdown of the FTP data connection when -m is not given, while curl stops waiting after 2 s. Measure first (Record-CurlExchange.ps1 -Ftp with a data connection held open under TLS, curl 8.24.0 from DarkFactory/SessionLanes/Get-ReferenceCurl.ps1); if it does not reproduce, say so in Notes and close the task with a test.

## Acceptance criteria

- [ ] Notes state what curl 8.24.0 and Curl each did, measured, against a server that never answers the data connection's TLS shutdown, without -m.
- [ ] A focused unit test pins the measured behaviour, and Curl matches it.
- [ ] Changed libraries stay inside the four quality gates.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 4dcd775c 1dbb1651 aa16e487.
