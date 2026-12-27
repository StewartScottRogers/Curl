---
id: BL-7099
title: Curl.Extended.Protocol.S3.UnitTests hangs under code coverage on the Windows lane PC
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/S3/Curl.Extended.Protocol.S3.UnitTests]
requirement: none
created: 2026-12-22
completed:
---
# BL-7099 — Curl.Extended.Protocol.S3.UnitTests hangs under code coverage on the Windows lane PC

## Goal

dotnet test of Curl.Extended.Protocol.S3.UnitTests with coverage collection finishes on Windows.

## Context

Measured on 2026-12-22 during BL-6996 (lane worktree, SDK 10.0.405): with --collect "Code Coverage;Format=cobertura" the testhost stayed suspended with 0 CPU for over 8 minutes, three separate times, so Measure-CodeQuality.ps1 cannot finish for any library the project reaches. Around 11:49 other lanes' testhosts were seen suspended the same way for other projects, so the cause may be the collector on a loaded machine rather than this project; that was not established.

## Acceptance criteria

- [ ] The project runs to completion under coverage, or the cause is named in Notes with what was measured.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: fff958a3.
