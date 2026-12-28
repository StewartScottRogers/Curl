---
id: BL-7534
title: Report proxy_used as 1 when the connect to a proxy for tftp fails
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/TransferReport.cs, Transfer/Engine/Curl.Engine.UnitLibrary/]
requirement: none
created: 2026-12-28
completed:
---
# BL-7534 — Report proxy_used as 1 when the connect to a proxy for tftp fails

## Goal

`%{proxy_used}` is `1` when the connect to a proxy for a `tftp://` URL fails, as in curl 8.24.0.

## Context

Found by session lane 6 on 2026-12-28 during BL-7406, measured with curl 8.24.0 on Linux: with `-x` naming a proxy that cannot be reached and a `tftp://` URL, curl prints `1` and Curl `0`. The other schemes measured agree. Where the value is lost was not looked into; `touches` is a first guess.

## Acceptance criteria

- [ ] The case in Context is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins the fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 6540bd9f d85d3d1d c271975f.
