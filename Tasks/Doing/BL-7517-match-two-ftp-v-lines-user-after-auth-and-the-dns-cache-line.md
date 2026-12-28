---
id: BL-7517
title: Match two FTP -v lines, > USER after AUTH and the DNS cache line before EPRT
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7517 — Match two FTP -v lines, > USER after AUTH and the DNS cache line before EPRT

## Goal

An FTP transfer's `-v` output has curl 8.24.0's lines after `AUTH` and before `EPRT` on a reused connection.

## Context

Found by session lane 3 on 2026-12-27 during BL-7468. Measured with curl 8.24.0 on Windows and Linux. After `AUTH SSL` or `AUTH TLS` is accepted, curl sends `USER` but writes no `> USER ...` line; Curl writes one. For a second active transfer (`-P -`) on a kept connection curl writes `Hostname 127.0.0.1 was found in DNS cache` before `> EPRT`; Curl does not. BL-7494 works on other `-v` lines of the same file.

## Acceptance criteria

- [ ] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
