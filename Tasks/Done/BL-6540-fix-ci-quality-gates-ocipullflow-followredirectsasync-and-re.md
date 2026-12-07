---
id: BL-6540
title: Fix CI quality gates: OciPullFlow.FollowRedirectsAsync and ReportAuthRetryRewind complexity, Http2StreamConnection.TakeUnfinishedHead branch coverage
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Extended/Protocols/OciRegistry/Curl.Extended.Protocol.OciRegistry.UnitLibrary/Client/OciPullFlow.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthReports.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6540 — Fix CI quality gates: OciPullFlow.FollowRedirectsAsync and ReportAuthRetryRewind complexity, Http2StreamConnection.TakeUnfinishedHead branch coverage

## Goal

The CI `Quality gates (windows-latest)` job passes again for the three members below, with no threshold changed.

## Context

CI runs 47836557396 (commit `1091b1ea0d`) and 47844165968 (`be6912e0b3`) on `work/dark-factory` failed `Quality gates (windows-latest)` in "Measure coverage, complexity and CRAP" (`Measure-CodeQuality.ps1`, which measures complexity from the coverage report and is stricter than CA1502 for async methods and lambdas):

- `OciPullFlow.FollowRedirectsAsync (async) is outside a gate: complexity` (added by BL-6521, EXT-164)
- `HttpProtocolHandler.ReportAuthRetryRewind(...) is outside a gate: complexity` (changed by BL-6481, STD-328)
- `Http2StreamConnection.TakeUnfinishedHead(Http2ProtocolException, IReadOnlyList<HeaderField>) is outside a gate: branch` (added by BL-6517, STD-362)

A fourth, `Http2Session.ReadAndRouteFrameAsync (async)` complexity, is fixed by the lane working BL-6493 in that file, not here.

Thresholds in `CodeMetricsConfig.txt` are Stewart's; never raise one. Split methods by extracting well-named helpers (root `CLAUDE.md`, "Say what it does"), and add tests for any uncovered branch rather than excluding it.

## Acceptance criteria

- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` (or its per-library form) reports none of the three members outside a gate.
- [x] Behaviour is unchanged: the existing tests of the OciRegistry and HTTP libraries pass unchanged, including `FitnessExt164Tests`, `FitnessStd328Tests` and `FitnessStd362Tests`.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green for the changed libraries' test projects.

## Notes
Measured with `Measure-CodeQuality.ps1 -Library Curl.Extended.Protocol.OciRegistry.UnitLibrary,Curl.Original.Protocol.Http.UnitLibrary`: before the change CI listed `OciPullFlow.FollowRedirectsAsync` (complexity), `HttpProtocolHandler.ReportAuthRetryRewind` (complexity) and `Http2StreamConnection.TakeUnfinishedHead` (branch); after, none is listed and OciRegistry has 0 failing members at 100% line and branch.
- `FollowRedirectsAsync`: extracted `IsRedirect`, `ThrowWhenRedirectLimitReached`, `ThrowWhenRedirectProtocolDisabled`.
- `ReportAuthRetryRewind`: extracted `IsAuthChallengeRetried`.
- `TakeUnfinishedHead`: two tests in `FitnessStd362Tests` (fields without `:status`; final head already received) cover the branches directly.
- `Http3StreamConnection.PromisedBodyLengthOf` (added by BL-6491 after the CI run) was also at complexity 12; split into `HasNoBodyByRule`, `FirstContentLengthValue`, `ParsedContentLength`.
- Still listed: `Http2Session.ReadAndRouteFrameAsync` complexity, which BL-6493 fixes in that file.
- Tests: OciRegistry 247 passed; Http 3059 passed, 44 skipped; `dotnet build Curl.slnx -warnaserror` clean.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 7236f4a0 0b7318aa 6241be25.
- 2026-12-07: Doing -> Done. Three CI quality-gate members fixed by extraction and two tests; PromisedBodyLengthOf fixed too
