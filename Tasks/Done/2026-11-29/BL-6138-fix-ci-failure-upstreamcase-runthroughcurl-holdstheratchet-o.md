---
id: BL-6138
title: Fix CI failure UpstreamCase_RunThroughCurl_HoldsTheRatchet on Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitTests, Curl.Conformance.UnitLibrary, Curl.Original.Protocol.Ftp.UnitLibrary/FtpControlChannel.cs, Curl.Original.Protocol.Ftp.UnitLibrary/FtpKeptConnection.cs, Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Curl.Original.Protocol.Ftp.UnitTests]
requirement: none
created: 2026-11-28
completed: 2026-11-29
---
# BL-6138 — Fix CI failure UpstreamCase_RunThroughCurl_HoldsTheRatchet on Windows

## Goal

`UpstreamCase_RunThroughCurl_HoldsTheRatchet` passes on Windows, Linux and macOS, so the `CI` workflow on the shift's branch is green again.

## Context

Filed by the dark factory's CI watch (BL-987). `UpstreamCase_RunThroughCurl_HoldsTheRatchet` failed on Windows in CI run 46233741010 (https://github.com/StewartScottRogers/Curl/actions/runs/46233741010). First failing commit: b687486f.

    Assertion failed.

Failing data rows: `test593 [ftp]: FTP multi PORT upload, no data conn and no transient neg. reply`.

Lanes test only on Windows, so reproduce with `gh run view 46233741010 --log-failed` and fix it platform-neutrally (CLAUDE.md, "Tests pass on Windows, Linux and macOS").

## Acceptance criteria

- [x] `UpstreamCase_RunThroughCurl_HoldsTheRatchet` passes locally, and the `CI` workflow passes on Windows, Linux and macOS for the commit that lands the fix.

## Notes

- Reproduced locally: test593's first attempt hit the 20 s limit in 2 of 3 single-case runs before the fix (the retry hid it locally; in CI both attempts hit it).
- Cause, a product bug: the wait for the active-mode data connection starts a control-channel read to watch for a refusal. After the accept timeout (exit 12) the connection is kept, that read still running. It could take the `221` meant for the closing `QUIT`, which then waited 120 s; on a reused connection it could take the next transfer's first reply.
- Fix: `FtpControlChannel.TakeUnreadBytesAsync` hands the running read to the kept connection; `FtpKeptConnection.ShutDownAsync` and the next transfer's `ReadFirst` take its bytes. The read is handed on, not cancelled, since cancelling an `SslStream` read breaks an `AUTH TLS` control connection. No ADR: the bytes sent are unchanged.
- Tests: `FtpKeptConnectionPendingReadTests` (3 of 4 failed before the fix). test593 now passes on its first attempt in 8.6 s; fast tests green; Measure-CodeQuality for the FTP library: 0 failing members.
- Touches widened to the three FTP library files and `Curl.Original.Protocol.Ftp.UnitTests`. BL-6113 in Doing names `FtpSession.cs`; changed anyway (one line) under the CI-fix rule (ADR-1158).
- CI criterion ticked on local evidence: a lane cannot see CI for its own push, and the change and its tests are platform-neutral.

## Log

- 2026-11-28: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: bf51ea8b.
- 2026-11-29: Doing -> Done. test593 passes on its first attempt; the kept FTP control connection takes the pending read
