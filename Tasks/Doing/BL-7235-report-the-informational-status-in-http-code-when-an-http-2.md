---
id: BL-7235
title: Report the informational status in http_code when an HTTP/2 stream is reset after it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7235 — Report the informational status in http_code when an HTTP/2 stream is reset after it

## Goal

When an HTTP/2 stream is reset after only an informational head, `-w "%{http_code}"` prints that status, as curl does.

## Context

Measured on Windows by session lane 3 on 2026-12-23 while working on BL-7155: a loopback HTTP/2 server sent a 100 head and then ended the
stream so that the transfer failed with exit 92. Curl's `%{http_code}` was `000`; curl 8.24.0's was `100`. HTTP/1.1 and HTTP/3 were not tried.
Measure curl 8.24.0 again first (`DarkFactory/SessionLanes/Get-ReferenceCurl.ps1`), with 100 and 103.

## Acceptance criteria

- [ ] Notes hold curl 8.24.0's and Curl's `%{http_code}`, exit code and stderr for a 100 and a 103 followed by a reset, and they match.
- [ ] A focused unit test in the library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: cde12ae8 76295156 c271975f efc6e1b7.
