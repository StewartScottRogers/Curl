---
id: BL-7702
title: Find why the per-host connection cap test sometimes opens fewer connections than the cap
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitTests/MaxConnectionsPerHostReuseTests.cs]
requirement: none
created: 2027-01-01
completed:
---
# BL-7702 — Find why the per-host connection cap test sometimes opens fewer connections than the cap

## Goal

`PerformAsync_FiftyTransfersToOneKeepAliveServer_OpensExactlyTheCapConnections` passes every run, or the engine defect behind a low count is fixed.

## Context

Measured 2027-01-01 on Windows (lane 3, BL-7698): in one full `Curl.Engine.UnitTests` run the cap 10 row accepted 8 connections; five reruns of the class passed. Not read: whether early transfers can finish and return connections before the later ones start, which would make the expected count timing-dependent.

## Acceptance criteria

- [ ] The Notes say why fewer connections than the cap can be opened, and the test or the engine is changed so the row cannot fail that way.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 791a93db.
