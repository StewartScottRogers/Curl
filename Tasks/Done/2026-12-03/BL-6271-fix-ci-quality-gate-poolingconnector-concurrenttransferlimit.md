---
id: BL-6271
title: Fix CI quality gate: PoolingConnector.ConcurrentTransferLimitOf complexity 12
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/PoolingConnector.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6271 — Fix CI quality gate: PoolingConnector.ConcurrentTransferLimitOf complexity 12

## Goal

`PoolingConnector.ConcurrentTransferLimitOf(PoolEntry, ConnectionPoolKey)` is at cyclomatic complexity
10 or less, as the coverage report measures it, so the CI quality gate passes.

## Context

BL-6234 (commit `a580d2120f`, "-Z transfers join an HTTP/2 connection only after the server's
SETTINGS") changed `Curl.Networking.UnitLibrary/PoolingConnector.cs:434`. CI run 47009954043's
`Quality gates` job measured the method at complexity 12.

Split it into named steps, for example "is the limit settled" and "what is the limit", and keep
behaviour identical. Do not raise a threshold.

## Acceptance criteria

- [x] `Measure-CodeQuality.ps1`, scoped to `Curl.Networking.UnitLibrary` or run whole, reports `ConcurrentTransferLimitOf` and any extracted method at complexity 10 or less, with 100% line and branch coverage kept.
- [x] `PoolingConnectorSettledLimitTests`, `Http2SessionMaxConcurrentStreamsTests` and the rest of `Curl.Networking.UnitTests` pass.
- [x] `dotnet build` is clean.

## Notes

Measured by Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary (0 failing members): ConcurrentTransferLimitOf complexity 8 (was 12), extracted IsShareable 2, IsConcurrentTransferLimitSettled 2; all 100% line and branch. Curl.Networking.UnitTests: 5197 passed, 0 failed, 35 skipped.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: e46b3c2f 82c6a673 42b24d12.
- 2026-12-02: Doing -> Done. ConcurrentTransferLimitOf split into IsShareable and IsConcurrentTransferLimitSettled; complexity 8, coverage 100%
