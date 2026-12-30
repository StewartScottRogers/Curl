---
id: BL-7634
title: Give %{http_code} 000 when an FTP data connection's CONNECT reply stalls until the time limit
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7634 — Give %{http_code} 000 when an FTP data connection's CONNECT reply stalls until the time limit

## Goal

When a proxy's 200 reply to an FTP data connection's CONNECT stalls until the time limit, `%{http_code}` is curl 8.24.0's 000.

## Context

Measured in BL-7606 (curl 8.24.0, Windows and Linux, `-p -m 2`, proxy answering the data CONNECT with all or part of `HTTP/1.1 200 OK` and then nothing): curl gives `%{http_code}` 000, Curl 229, the control connection's EPSV code. Counts and `%{http_connect}` match. BL-7599 measured a stalled 403, where `%{http_code}` matched. Read only: start at ADR-2037 and `AbortedHeadRecordingTransferEvents`.

## Acceptance criteria

- [ ] `%{http_code}` matches curl 8.24.0 for a stalled 200 and a stalled 403 data CONNECT, pinned by a unit test.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 457f57c3 c271975f efc6e1b7.
