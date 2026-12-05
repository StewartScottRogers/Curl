---
id: BL-6125
title: ftp: a download that fails before any data byte reports time_starttransfer as the total; check curl, which printed 0
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6099]
touches: [Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Curl.Original.Protocol.Ftp.UnitTests/FtpFailedTransferTimingTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-12-02
---
# BL-6125 — ftp: a download that fails before any data byte reports time_starttransfer as the total; check curl, which printed 0

## Goal

An `ftp` download that fails after its data connection is ready and before any data byte reports `%{time_starttransfer}` as real curl does.

## Context

Found while doing BL-6099 (2026-11-28, Windows, curl 8.22.0 Schannel, `Record-CurlExchange.ps1 -Ftp -FtpReply 'RETR=150 ok','RETR=150 ok' -CurlArgs '-r','0-99',...`): exit 56 after about 5 s, curl wrote `%{time_starttransfer}` 0.000000, Curl wrote the total. Measure more such failures first (the recorded case may depend on how the recorder serves the data connection); `FtpSession.TimingsAt` stamps the time.

## Acceptance criteria

- [x] A download that fails before any data byte reports `%{time_starttransfer}` as measured from real curl, or Notes records that curl and Curl agree.
- [x] A focused unit test in `Curl.Original.Protocol.Ftp.UnitTests` pins the behaviour.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Measured 2026-11-29 (curl 8.22.0, Windows): a download whose data connection never returned a byte or an end of data (`RETR` 150 with nothing served: exit 56, or 28 under `-m 1`) writes `%{time_starttransfer}` 0.000000. One whose data connection ended with no byte (18, after 226 or 426) writes it below the total. A file `SIZE` announces as 0 bytes is the same: curl waits for the data connection to send or end and downloads nothing.
- Fix: `FtpSession` stamps `TIMER_STARTTRANSFER` when a download's first read of the data connection returns (a byte or an end of data), not at the first byte written; a failed download with its data connection ready and no read returned reports none (`-w` writes 0). A 0-byte `SIZE` waits for one read and takes nothing.
- The lane's runs timed out twice with this work uncommitted; it was recovered from its stash on 2026-12-02 and finished interactively. `CopyDataAsync` was at complexity 12; `WriteWithinMaxFileSizeAsync` and `ReportAnnouncedSizeRead` were split out of it.
- Verified: solution build clean, 0 warnings; FTP fast tests 1419 passed; `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Ftp.UnitLibrary` 100/100, 0 failing members, worst CRAP 10.
- Platform: no paths, OS text or sockets; the tests use scripted connections, so Linux and macOS behave the same.

## Log

- 2026-11-28: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 4af12658 cb5e3aed 3d836d5e.
- 2026-11-29: Doing -> Blocked. Stewart: dark factory timed out after 120 min and again after 30 min of overtime; see Z:\repos\Curl.logs\BL-6125-20261129-030034-L2.jsonl
- 2026-12-02: Blocked -> Doing. Criteria at claim: 4af12658 cb5e3aed 3d836d5e.
- 2026-12-02: Doing -> Done. Recovered from the lane's stash and finished interactively; build clean, FTP tests and quality gates pass.
