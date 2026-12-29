---
id: BL-7598
title: End a broken CONNECT-UDP tunnel with curl's exit code, message and connect count
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.UdpTunnel.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Http3Refusals.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7598 — End a broken CONNECT-UDP tunnel with curl's exit code, message and connect count

## Goal

A CONNECT-UDP tunnel that breaks or stays silent ends as curl 8.24.0 ends it.

## Context

Measured against curl 8.24.0 by lane 3 in BL-7587; its Notes hold the cases.

1. `%{num_connects}` is 0 where curl gives 1, when no status line came.
2. A tunnel closed as soon as it opened gives exit 55 on Windows and 56 on Linux; curl gives 56 and 28.
3. A silent tunnel under `--connect-timeout` gives 55; curl gives 28.
4. A silent proxy under `--connect-timeout` says `Connection timeout`; curl says `Proxy CONNECT aborted due to timeout`.
5. CONNECT-UDP to an HTTP/2 proxy is not measured.

## Acceptance criteria

- [ ] Points 1 to 4 give curl's exit code, message and `%{num_connects}` on Windows and Linux.
- [ ] CONNECT-UDP to an HTTP/2 proxy is measured for a success, a refusal and a close, and matches or is named in Notes.
- [ ] The BL-7587 cases still match.
- [ ] Unit tests pin each fixed case, on its own platform where curl's answer differs.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: ebda754e 4d643a2e 4ddba670 36831e26 c271975f efc6e1b7.
