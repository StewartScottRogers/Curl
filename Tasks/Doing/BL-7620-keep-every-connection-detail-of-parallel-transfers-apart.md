---
id: BL-7620
title: Keep every connection detail of parallel transfers apart
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7620 — Keep every connection detail of parallel transfers apart

## Goal

With `-Z`, `-w` reports each transfer's own end points, connect times, `%{errno}`, proxy error and response codes.

## Context

Found by lane 4 during BL-7615, which settled the CONNECT reply fields. The other fields of the shared `ConnectionEndPointRecorder` (end points, `connectionRecorded`, connect timings, `osErrno`, `proxyError`, response codes) are still shared among transfers.

## Acceptance criteria

- [ ] Tests with two overlapping transfers show each mixed value first, then pass.
- [ ] Every field of the recorder is per transfer, or Notes says why it may be shared.
- [ ] `libcurl` multi transfers are checked for the same fault.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: eb3af557 29e619a0 5ceaf4ef c271975f efc6e1b7.
