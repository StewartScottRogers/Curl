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
completed:
---
# BL-6125 — ftp: a download that fails before any data byte reports time_starttransfer as the total; check curl, which printed 0

## Goal

An `ftp` download that fails after its data connection is ready and before any data byte reports `%{time_starttransfer}` as real curl does.

## Context

Found while doing BL-6099 (2026-11-28, Windows, curl 8.22.0 Schannel, `Record-CurlExchange.ps1 -Ftp -FtpReply 'RETR=150 ok','RETR=150 ok' -CurlArgs '-r','0-99',...`): exit 56 after about 5 s, curl wrote `%{time_starttransfer}` 0.000000, Curl wrote the total. Measure more such failures first (the recorded case may depend on how the recorder serves the data connection); `FtpSession.TimingsAt` stamps the time.

## Acceptance criteria

- [ ] A download that fails before any data byte reports `%{time_starttransfer}` as measured from real curl, or Notes records that curl and Curl agree.
- [ ] A focused unit test in `Curl.Original.Protocol.Ftp.UnitTests` pins the behaviour.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 4af12658 cb5e3aed 3d836d5e.
- 2026-11-29: Doing -> Blocked. Stewart: dark factory timed out after 120 min and again after 30 min of overtime; see Z:\repos\Curl.logs\BL-6125-20261129-030034-L2.jsonl
