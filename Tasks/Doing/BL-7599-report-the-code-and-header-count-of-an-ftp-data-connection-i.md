---
id: BL-7599
title: Report the code and header count of an FTP data connection its proxy refuses as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary/ConnectReplyHeaderCounting.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7599 — Report the code and header count of an FTP data connection its proxy refuses as curl does

## Goal

When a proxy refuses the tunnel for an FTP data connection, `%{http_code}` and `%{num_headers}` are curl 8.24.0's; a gopher tunnel that the server closes ends with curl's exit code on Windows.

## Context

Measured against curl 8.24.0 by lane 3 in BL-7587; its Notes hold the cases.

1. `%{http_code}` is 227 where curl gives 000.
2. `%{num_headers}` is 4 for curl's 3 with a control reply line holding a colon, 2 for 4 with `Content-Length: x`, 1 for 3 with a broken reply, and 1 for 0 after a success with such a control line.
3. Windows, `gopher` through a tunnel the server closes: exit 0 or 56 where curl gives 56 or 55.

## Acceptance criteria

- [ ] Points 1 and 2 are measured with curl 8.24.0 for passive transfers, a download, an upload and a listing, on Windows and Linux, and Curl's values are the same.
- [ ] Point 3 is measured several times on Windows; Curl gives curl's exit code where curl always gives the same one, and Notes name any case that differs by race.
- [ ] The BL-7587 cases still match.
- [ ] Unit tests pin each fixed case, on its own platform where curl's answer differs.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: f4324b0e 74ca09b3 4ddba670 36831e26 c271975f efc6e1b7.
