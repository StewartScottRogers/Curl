---
id: BL-7614
title: Set FailedBeforeRequest only when the transfer sent no request at all
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.Connecting.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7614 — Set FailedBeforeRequest only when the transfer sent no request at all

## Goal

`TransferReport.FailedBeforeRequest` is true only for a transfer that sent no request, as its documentation says.

## Context

Found by the shift-end review of 2026-12-29 (`347077159a..e70289edee`) by reading the code; not reproduced yet. After a 401 with `Connection: close`, a reconnect that fails reaches `FailedConnectReport` with the flag true, although a request went out. `ManagedEasyTransfer.Parsed.cs:188` then keeps the challenges of the perform before and drops the 401 just received. A redirect hop that cannot connect takes the same path.

## Acceptance criteria

- [ ] A test shows the wrong login state after a 401 whose reconnect fails, and curl 8.24.0's next request on the same handle is measured for that case and for a redirect.
- [ ] Curl's next request is the same as curl's, and the flag and its documentation agree.
- [ ] The BL-7591 and BL-7596 cases still match.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 61fec8a1 0dc08881 3df08c74 c271975f efc6e1b7.
