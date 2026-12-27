---
id: BL-7408
title: Steady the DoQ one-stream-per-query test that failed once on a loaded computer
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/EncryptedDns]
requirement: none
created: 2026-12-26
completed:
---
# BL-7408 — Steady the DoQ one-stream-per-query test that failed once on a loaded computer

## Goal

`ResolveAsync_Rfc9250Section4_2_SendsEachQueryOnItsOwnClientBidirectionalStreamEndedWithFin` passes on a loaded computer.

## Context

Seen once by session lane 2 on 2026-12-26 in `Curl.Extension.EncryptedDns.UnitTests` during a `Measure-CodeQuality.ps1` run with other lanes building: failed after 6 s. Not seen on CI. The cause was not looked into.

## Acceptance criteria

- [ ] The cause is named in Notes and the test no longer depends on the computer's load.

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 6e02aa52.
