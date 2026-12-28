---
id: BL-7518
title: Open a new connection for a second Digest challenge as curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7518 — Open a new connection for a second Digest challenge as curl does

## Goal

A Digest answer that the server refuses with a new challenge ends as it does in curl 8.24.0.

## Context

Found by session lane 3 on 2026-12-27. When the server refuses a Digest answer and closes, and the new connection is challenged again, curl 8.24.0 writes `Digest authentication problem, ignoring.` and `%{num_connects}` is 2. Curl answers the second challenge, and `%{num_connects}` is 1. Record the exact server exchange in Notes before changing anything: a challenge with `stale=true` must still be answered.

## Acceptance criteria

- [ ] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [ ] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
