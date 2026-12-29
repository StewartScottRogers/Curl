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
completed: 2026-12-28
---
# BL-7517 — Match two FTP -v lines, > USER after AUTH and the DNS cache line before EPRT

## Goal

An FTP transfer's `-v` output has curl 8.24.0's lines after `AUTH` and before `EPRT` on a reused connection.

## Context

Found by session lane 3 on 2026-12-27 during BL-7468. Measured with curl 8.24.0 on Windows and Linux. After `AUTH SSL` or `AUTH TLS` is accepted, curl sends `USER` but writes no `> USER ...` line; Curl writes one. For a second active transfer (`-P -`) on a kept connection curl writes `Hostname 127.0.0.1 was found in DNS cache` before `> EPRT`; Curl does not. BL-7494 works on other `-v` lines of the same file.

## Acceptance criteria

- [x] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Both lines measured with curl 8.24.0 on Windows and Linux; Curl equals them. The DNS cache line starts at the second active transfer of a run, also across two servers; new `FtpActiveAddressCache` (beyond `touches`).
- Commit 642e2c3e6e; CI run 52270308390 passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
- 2026-12-28: Doing -> Done. CI run 52273131629 passed
